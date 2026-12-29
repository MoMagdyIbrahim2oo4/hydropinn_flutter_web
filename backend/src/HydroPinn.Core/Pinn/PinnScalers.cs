namespace HydroPinn.Core.Pinn;

/// <summary>
/// Affine scaler used to map physical values to a normalized training range.
/// Port of ai_backend/pinn_service.py AffineScaler.
/// </summary>
public sealed record AffineScaler
{
    public double Minimum { get; }
    public double Maximum { get; }
    public double TargetMinimum { get; }
    public double TargetMaximum { get; }

    public AffineScaler(double minimum, double maximum, double targetMinimum = -1.0, double targetMaximum = 1.0)
    {
        if (maximum <= minimum || targetMaximum <= targetMinimum)
        {
            throw new ArgumentException("Scaler ranges must have positive width");
        }

        Minimum = minimum;
        Maximum = maximum;
        TargetMinimum = targetMinimum;
        TargetMaximum = targetMaximum;
    }

    public double Scale => (TargetMaximum - TargetMinimum) / (Maximum - Minimum);

    public double Transform(double value) => TargetMinimum + (value - Minimum) * Scale;

    /// <summary>Convert d(y)/d(x_norm) to d(y)/d(x_phys) for physical y.</summary>
    public double DerivativeToPhysical(double derivativeNormalized) => derivativeNormalized * Scale;

    /// <summary>Convert d2(y)/d(x_norm)2 to d2(y)/d(x_phys)2 for physical y.</summary>
    public double SecondDerivativeToPhysical(double derivativeNormalized) => derivativeNormalized * Scale * Scale;
}

/// <summary>Standard (z-score) output scaler. Port of StandardScaler.</summary>
public sealed record StandardScaler
{
    public double Mean { get; }
    public double StandardDeviation { get; }

    public StandardScaler(double mean, double standardDeviation)
    {
        if (standardDeviation <= 0)
        {
            throw new ArgumentException("Standard deviation must be positive");
        }

        Mean = mean;
        StandardDeviation = standardDeviation;
    }

    public double Scale => 1.0 / StandardDeviation;

    public double Transform(double value) => (value - Mean) / StandardDeviation;
}

public interface IScaler
{
    double Scale { get; }
}

public static class DerivativeScaling
{
    /// <summary>Scale d(y_norm)/d(x_norm) into physical output/input units.</summary>
    public static double FirstDerivativeToPhysical(double derivativeNormalized, AffineScaler inputScaler, AffineScaler outputScaler) =>
        derivativeNormalized * inputScaler.Scale / outputScaler.Scale;

    public static double FirstDerivativeToPhysical(double derivativeNormalized, AffineScaler inputScaler, StandardScaler outputScaler) =>
        derivativeNormalized * inputScaler.Scale / outputScaler.Scale;

    /// <summary>Scale d2(y_norm)/d(x_norm)2 into physical output/input2 units.</summary>
    public static double SecondDerivativeToPhysical(double derivativeNormalized, AffineScaler inputScaler, AffineScaler outputScaler) =>
        derivativeNormalized * inputScaler.Scale * inputScaler.Scale / outputScaler.Scale;

    public static double SecondDerivativeToPhysical(double derivativeNormalized, AffineScaler inputScaler, StandardScaler outputScaler) =>
        derivativeNormalized * inputScaler.Scale * inputScaler.Scale / outputScaler.Scale;
}
