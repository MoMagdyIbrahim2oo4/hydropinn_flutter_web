"""PINN scaling helpers and a fail-closed inference gate.

No validated model artifact or verified physical metadata is currently supplied.
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Any


class InferenceUnavailable(RuntimeError):
    def __init__(self, code: str, message: str):
        super().__init__(message)
        self.code = code


@dataclass(frozen=True)
class AffineScaler:
    minimum: float
    maximum: float
    target_minimum: float = -1.0
    target_maximum: float = 1.0

    def __post_init__(self) -> None:
        if self.maximum <= self.minimum or self.target_maximum <= self.target_minimum:
            raise ValueError("Scaler ranges must have positive width")

    @property
    def scale(self) -> float:
        return (self.target_maximum - self.target_minimum) / (self.maximum - self.minimum)

    def transform(self, value: float) -> float:
        return self.target_minimum + (value - self.minimum) * self.scale

    def derivative_to_physical(self, derivative_normalized: float) -> float:
        """Convert d(y)/d(x_norm) to d(y)/d(x_phys) for physical y."""
        return derivative_normalized * self.scale

    def second_derivative_to_physical(self, derivative_normalized: float) -> float:
        """Convert d²(y)/d(x_norm)² to d²(y)/d(x_phys)² for physical y."""
        return derivative_normalized * self.scale**2


@dataclass(frozen=True)
class StandardScaler:
    mean: float
    standard_deviation: float

    def __post_init__(self) -> None:
        if self.standard_deviation <= 0:
            raise ValueError("Standard deviation must be positive")

    @property
    def scale(self) -> float:
        return 1.0 / self.standard_deviation

    def transform(self, value: float) -> float:
        return (value - self.mean) / self.standard_deviation


def first_derivative_to_physical(
    derivative_normalized: float, input_scaler: AffineScaler, output_scaler: AffineScaler | StandardScaler
) -> float:
    """Scale d(y_norm)/d(x_norm) into physical output/input units."""
    return derivative_normalized * input_scaler.scale / output_scaler.scale


def second_derivative_to_physical(
    derivative_normalized: float, input_scaler: AffineScaler, output_scaler: AffineScaler | StandardScaler
) -> float:
    """Scale d²(y_norm)/d(x_norm)² into physical output/input² units."""
    return derivative_normalized * input_scaler.scale**2 / output_scaler.scale


@dataclass(frozen=True)
class ModelManifest:
    model_id: str
    model_version: str
    data_version: str
    validation_report: str
    status: str
    units: dict[str, str]
    domain: dict[str, list[float]]


class PinnInferenceService:
    def __init__(self, manifest: dict[str, Any] | None = None, predictor: Any = None):
        self.manifest = manifest
        self.predictor = predictor

    def predict(self, _request: dict[str, Any]) -> dict[str, Any]:
        if not self.manifest or not self.predictor:
            raise InferenceUnavailable("MODEL_NOT_REGISTERED", "No validated PINN model artifact is registered")
        if self.manifest.get("status") != "validated":
            raise InferenceUnavailable("MODEL_NOT_VALIDATED", "PINN artifact has not passed the scientific release gate")
        raise InferenceUnavailable("INFERENCE_ADAPTER_MISSING", "A verified model runtime adapter is required")
