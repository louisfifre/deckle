using System;

namespace Deckle.Catalog;

public static class MagnitudeGrain
{
    public static double StepFor(double minimum, double maximum, bool integer = false)
    {
        double span = Math.Abs(maximum - minimum);
        if (span <= 0) return 1;

        double raw = span / 40.0;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double normalized = raw / magnitude;
        double nice = normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10;
        double step = nice * magnitude;
        return integer ? Math.Max(1, step) : step;
    }

    public static int DecimalsFor(double stepFrequency)
    {
        if (stepFrequency <= 0) return 0;
        int decimals = 0;
        double step = stepFrequency;
        while (decimals < 6 && Math.Abs(step - Math.Round(step)) > 1e-9)
        {
            step *= 10;
            decimals++;
        }
        return decimals;
    }

    public static double Snap(double value, int decimals)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return value;
        double rounded = Math.Round(value, Math.Clamp(decimals, 0, 6), MidpointRounding.AwayFromZero);
        return rounded == 0 ? 0 : rounded;
    }

    public static Windows.Globalization.NumberFormatting.DecimalFormatter FieldFormatter(int decimals)
        => new()
        {
            IntegerDigits = 1,
            FractionDigits = 0,
            IsGrouped = false,
            NumberRounder = new Windows.Globalization.NumberFormatting.IncrementNumberRounder
            {
                Increment = Math.Pow(10, -decimals),
                RoundingAlgorithm = Windows.Globalization.NumberFormatting.RoundingAlgorithm.RoundHalfUp,
            },
        };
}
