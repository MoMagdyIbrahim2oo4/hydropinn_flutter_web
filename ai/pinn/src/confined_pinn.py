"""Constant-coefficient confined flow PINN. All tensors use physical coordinates.

The network normalizes internally so autograd applies the chain rule in physical
units. This module does not choose site parameters or boundary conditions.
"""
from __future__ import annotations

import torch
from torch import nn


class HeadNetwork(nn.Module):
    def __init__(self, lower, upper, width=48, depth=3, head_offset=0.0, head_scale=1.0):
        super().__init__()
        lo = torch.as_tensor(lower, dtype=torch.float64)
        hi = torch.as_tensor(upper, dtype=torch.float64)
        if lo.shape != (3,) or hi.shape != (3,) or not torch.isfinite(lo).all() or not torch.isfinite(hi).all() or not (hi > lo).all():
            raise ValueError("Finite increasing x,y,t bounds required")
        if not head_scale > 0:
            raise ValueError("head_scale must be positive")
        self.register_buffer("lower", lo)
        self.register_buffer("upper", hi)
        self.head_offset = float(head_offset)
        self.head_scale = float(head_scale)
        layers = []
        inputs = 3
        for _ in range(depth):
            layers.extend([nn.Linear(inputs, width), nn.Tanh()])
            inputs = width
        layers.append(nn.Linear(inputs, 1))
        self.net = nn.Sequential(*layers).double()

    def forward(self, xyz):
        normalized = 2 * (xyz - self.lower) / (self.upper - self.lower) - 1
        return self.head_offset + self.head_scale * self.net(normalized)


def derivatives(head, xyz):
    first = torch.autograd.grad(head, xyz, torch.ones_like(head), create_graph=True)[0]
    second_x = torch.autograd.grad(first[:, 0:1], xyz, torch.ones_like(first[:, 0:1]), create_graph=True)[0]
    second_y = torch.autograd.grad(first[:, 1:2], xyz, torch.ones_like(first[:, 1:2]), create_graph=True)[0]
    return first, second_x, second_y


def residual(model, xyz, conductivity, storage, source):
    """Ss*h_t - Kxx*h_xx - Kxy*h_xy - Kyx*h_yx - Kyy*h_yy - q.

    conductivity is constant in space, source is supplied in inverse time.
    xyz must have requires_grad enabled and source must broadcast to (N,1).
    """
    head = model(xyz)
    first, dx, dy = derivatives(head, xyz)
    k = conductivity
    return (storage * first[:, 2:3] - k[0][0] * dx[:, 0:1]
            - k[0][1] * dx[:, 1:2] - k[1][0] * dy[:, 0:1]
            - k[1][1] * dy[:, 1:2] - source)


def train_step(model, optimizer, collocation, source, conductivity, storage,
               observed_xyz, observed_head, boundary_xyz, boundary_head,
               initial_xyz, initial_head, residual_scale=1.0, head_scale=1.0):
    """One step with explicitly supplied initial/boundary observations.

    Boundary values here are Dirichlet only. No default physical conditions.
    """
    if residual_scale <= 0 or head_scale <= 0:
        raise ValueError("Loss scales must be positive")
    optimizer.zero_grad()
    points = collocation.detach().clone().requires_grad_(True)
    physics = (residual(model, points, conductivity, storage, source) / residual_scale).square().mean()
    terms = {"physics": physics}
    for name, coords, values in (("observations", observed_xyz, observed_head),
                                 ("boundary", boundary_xyz, boundary_head),
                                 ("initial", initial_xyz, initial_head)):
        if coords is not None and len(coords):
            terms[name] = ((model(coords) - values) / head_scale).square().mean()
    loss = sum(terms.values())
    loss.backward()
    optimizer.step()
    return {key: float(value.detach()) for key, value in terms.items()} | {"total": float(loss.detach())}
