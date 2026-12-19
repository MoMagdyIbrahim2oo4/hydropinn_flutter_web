import importlib.util
import os
import unittest
from pathlib import Path
from unittest.mock import patch

from ai_backend.pinn_demo import DemoUnavailable, PinnDemo


class DemoTests(unittest.TestCase):
    def test_disabled_by_default(self):
        with patch.dict(os.environ, {}, clear=True):
            with self.assertRaises(DemoUnavailable):
                PinnDemo().predict({"x": .5, "y": .5, "t": .5})

    @unittest.skipUnless(importlib.util.find_spec("torch") and
                         Path("ai/pinn/outputs/benchmark/synthetic_benchmark.pt").exists(),
                         "Synthetic checkpoint and torch required")
    def test_checkpoint_and_domain(self):
        demo = PinnDemo("ai/pinn/outputs/benchmark/synthetic_benchmark.pt")
        result = demo.predict({"x": .5, "y": .5, "t": .5})
        self.assertFalse(result["fieldValidated"])
        self.assertEqual(result["status"], "synthetic_demo_only")
        for invalid in ({"x": 2, "y": 0, "t": 0}, {"x": 0, "y": 0}, {"x": True, "y": 0, "t": 0}):
            with self.assertRaises(ValueError):
                demo.predict(invalid)
