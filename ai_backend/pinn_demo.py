"""Opt-in synthetic PINN demonstration. Never accepts field coordinates."""
import os
from pathlib import Path


class DemoUnavailable(RuntimeError):
    pass


class PinnDemo:
    def __init__(self, path=None):
        self.path = path or os.getenv("HYDROPINN_PINN_DEMO_CHECKPOINT")
        self.model = None
        if not self.path:
            return
        try:
            import torch
            from ai.pinn.src.confined_pinn import HeadNetwork
            data = torch.load(Path(self.path), map_location="cpu", weights_only=True)
            if (data.get("purpose") != "synthetic_dimensionless_benchmark_only"
                    or data.get("lower") != [0, 0, 0] or data.get("upper") != [1, 1, 1]
                    or data.get("width") != 32 or data.get("depth") != 3):
                raise ValueError("Unexpected checkpoint metadata")
            model = HeadNetwork([0, 0, 0], [1, 1, 1], width=32, depth=3)
            model.load_state_dict(data["state_dict"])
            self.model = model.eval()
        except Exception as exc:
            raise DemoUnavailable("Synthetic demo checkpoint could not be loaded") from exc

    def predict(self, body):
        if self.model is None:
            raise DemoUnavailable("Configure the synthetic demo checkpoint first")
        values = [body.get(k) for k in ("x", "y", "t")]
        if any(type(v) not in (int, float) or not 0 <= v <= 1 for v in values):
            raise ValueError("x, y and t must be dimensionless numbers between 0 and 1")
        import torch
        with torch.no_grad():
            head = float(self.model(torch.tensor([values], dtype=torch.float64)).item())
        return {"status": "synthetic_demo_only", "value": head, "units": "dimensionless",
                "modelVersion": "manufactured-v1", "fieldValidated": False,
                "inputs": dict(zip(("x", "y", "t"), values))}
