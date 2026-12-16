using System.Globalization;

namespace Deckle.Folders;

public static class CaptureDataFormat
{
    private const char NoBreakSpace = ' ';
    private const string Separator = " · ";

    public static string? Taken(CaptureData data, CultureInfo culture) =>
        data.Taken is { } t ? $"{t.ToString(culture.DateTimeFormat.LongDatePattern, culture)}, {t.ToString(culture.DateTimeFormat.ShortTimePattern, culture)}" : null;

    public static string? Camera(CaptureData data)
    {
        string? make = data.CameraMake;
        string? model = data.CameraModel;
        if (model is null) return make;
        if (make is null) return model;
        string firstWord = make.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        return model.StartsWith(firstWord, StringComparison.OrdinalIgnoreCase) ? model : $"{make} {model}";
    }

    public static string? Lens(CaptureData data, CultureInfo culture) =>
        data.Lens ?? (data.FocalLengthMm is { } f ? $"{f.ToString("0.#", culture)}{NoBreakSpace}mm" : null);

    public static string? Exposure(CaptureData data, CultureInfo culture)
    {
        var parts = new List<string>(3);
        if (data.Exposure is { } e) parts.Add(Shutter(e, culture));
        if (data.FNumber is { } n) parts.Add($"f/{n.ToString("0.#", culture)}");
        if (data.Iso is { } iso) parts.Add($"ISO{NoBreakSpace}{iso.ToString(culture)}");
        return parts.Count == 0 ? null : string.Join(Separator, parts);
    }

    public static string? Place(CaptureData data, CultureInfo culture)
    {
        if (data.Place is not { } p) return null;
        string lat = $"{Math.Abs(p.Latitude).ToString("0.0000", culture)}°{NoBreakSpace}{(p.Latitude >= 0 ? "N" : "S")}";
        string lon = $"{Math.Abs(p.Longitude).ToString("0.0000", culture)}°{NoBreakSpace}{(p.Longitude >= 0 ? "E" : West(culture))}";
        return $"{lat}, {lon}";
    }

    private static string West(CultureInfo culture) => culture.TwoLetterISOLanguageName == "fr" ? "O" : "W";

    private static string Shutter(ExposureTime e, CultureInfo culture)
    {
        double seconds = e.Seconds;
        if (seconds >= 1) return $"{seconds.ToString("0.#", culture)}{NoBreakSpace}s";
        long denominator = (long)Math.Round(1 / seconds);
        return $"1/{denominator.ToString(culture)}{NoBreakSpace}s";
    }
}
