using System;
using System.Globalization;

namespace Deckle.Catalog;

public static class DefaultValueText
{
    public static string Magnitude(double value, int decimals, string? unit, IFormatProvider? provider = null)
    {
        int digits = Math.Clamp(decimals, 0, 6);
        string number = MagnitudeGrain.Snap(value, digits)
            .ToString(digits == 0 ? "0" : "0." + new string('#', digits), provider ?? CultureInfo.CurrentCulture);
        return string.IsNullOrEmpty(unit) ? number : number + " " + unit;
    }

    public static string? Choice(ChoiceArgs args, object? value, Func<string, string> optionLabel)
    {
        foreach (ChoiceOption option in args.Options)
            if (Equals(option.Value, value)) return optionLabel(option.LabelKey);
        return null;
    }

    public static string? Text(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value;
}
