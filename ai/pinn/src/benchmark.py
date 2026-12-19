"""Train a dimensionless manufactured-solution PINN. No Egypt predictions."""
import argparse
import json
import math
from pathlib import Path

import torch

from .confined_pinn import HeadNetwork, train_step, residual


def exact(points):
    x, y, t = points.split(1, dim=1)
    return torch.sin(math.pi * x) * torch.sin(math.pi * y) * torch.exp(-t)


def run(steps=2000, seed=42, output=None):
    torch.set_num_threads(1)
    torch.manual_seed(seed)
    def sample(n):
        return torch.rand(n, 3, dtype=torch.float64)
    collocation = sample(256)
    q = (2 * math.pi**2 - 1) * exact(collocation)
    boundary = sample(128)
    for i in range(4):
        boundary[i*32:(i+1)*32, i//2] = float(i % 2)
    initial = sample(128)
    initial[:, 2] = 0
    observed = sample(96)
    model = HeadNetwork([0, 0, 0], [1, 1, 1], width=32, depth=3)
    optimizer = torch.optim.Adam(model.parameters(), lr=0.001)
    for _ in range(steps):
        losses = train_step(model, optimizer, collocation, q, [[1, 0], [0, 1]], 1,
                            observed, exact(observed), boundary, exact(boundary),
                            initial, exact(initial), residual_scale=10)
    test = sample(1024)
    with torch.no_grad():
        error = model(test) - exact(test)
        rmse = float(error.square().mean().sqrt())
        mae = float(error.abs().mean())
    points = test.clone().requires_grad_(True)
    r = residual(model, points, [[1, 0], [0, 1]], 1,
                 (2 * math.pi**2 - 1) * exact(points))
    report = {"status": "synthetic_dimensionless_benchmark_only", "seed": seed,
              "steps": steps, "testPoints": len(test), "testRmse": rmse,
              "testMae": mae, "testResidualRms": float(r.detach().square().mean().sqrt()),
              "finalTrainingLoss": losses, "egyptValidated": False}
    if output:
        folder = Path(output)
        folder.mkdir(parents=True, exist_ok=True)
        (folder / "benchmark_report.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
        torch.save({"state_dict": model.state_dict(), "purpose": report["status"],
                    "width": 32, "depth": 3, "lower": [0, 0, 0], "upper": [1, 1, 1]},
                   folder / "synthetic_benchmark.pt")
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--steps", type=int, default=2000)
    parser.add_argument("--output", default="ai/pinn/outputs/benchmark")
    args = parser.parse_args()
    if args.steps < 1:
        parser.error("--steps must be positive")
    print(json.dumps(run(args.steps, output=args.output), indent=2))
