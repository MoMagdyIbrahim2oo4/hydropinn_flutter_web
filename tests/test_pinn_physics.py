import importlib.util
import unittest

TORCH_AVAILABLE = importlib.util.find_spec("torch") is not None


@unittest.skipUnless(TORCH_AVAILABLE, "Install PyTorch to run PINN tests")
class PinnPhysicsTests(unittest.TestCase):
    def test_scaled_derivatives_and_anisotropic_residual(self):
        import torch
        from ai.pinn.src.confined_pinn import HeadNetwork, residual

        # Exercise the physical-coordinate scaling through the actual network.
        model = HeadNetwork([2, 4, 10], [12, 24, 40], width=4, depth=1,
                            head_offset=7, head_scale=3)
        xyz = torch.tensor([[5., 9., 20.]], dtype=torch.float64, requires_grad=True)
        value = residual(model, xyz, [[2., .3], [.3, 1.]], 0.4, 0.)
        self.assertTrue(torch.isfinite(value).all())
        value.square().mean().backward()
        self.assertTrue(any(p.grad is not None for p in model.parameters()))

    def test_manufactured_polynomial(self):
        import torch
        from ai.pinn.src.confined_pinn import residual
        def polynomial(p):
            x, y, t = p.split(1, dim=1)
            return x*x + 3*x*y + 2*y*y + 4*t
        p = torch.tensor([[2., 3., 1.], [1., 2., 5.]], dtype=torch.float64, requires_grad=True)
        # 0.5*4 - 2*2 - 0.3*3 - 0.3*3 - 1*4 = -7.8
        actual = residual(polynomial, p, [[2., .3], [.3, 1.]], .5, 0.)
        self.assertTrue(torch.allclose(actual, torch.full_like(actual, -7.8)))

    def test_invalid_bounds(self):
        from ai.pinn.src.confined_pinn import HeadNetwork
        with self.assertRaises(ValueError):
            HeadNetwork([0, 0, 0], [1, 0, 1])
