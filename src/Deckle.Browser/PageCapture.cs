namespace Deckle.Browser;

public enum CaptureFormat
{
    Png,
    WebP,
    Pdf,
}

public enum CaptureMethod
{
    Screenshot,
    PrintToPdf,
}

public static class PageCapture
{
    public static IReadOnlyList<(CaptureFormat Format, string Extension)> Formats { get; } =
    [
        (CaptureFormat.Png, ".png"),
        (CaptureFormat.WebP, ".webp"),
        (CaptureFormat.Pdf, ".pdf"),
    ];

    public static CaptureFormat? FormatOf(string extension)
    {
        foreach ((CaptureFormat format, string known) in Formats)
            if (string.Equals(extension, known, StringComparison.OrdinalIgnoreCase)) return format;
        return null;
    }

    public static CaptureMethod MethodOf(CaptureFormat format) =>
        format == CaptureFormat.Pdf ? CaptureMethod.PrintToPdf : CaptureMethod.Screenshot;

    public static CaptureMethod? MethodOfExtension(string extension) =>
        FormatOf(extension) is { } format ? MethodOf(format) : null;

    public static string? ScreenshotFormatName(CaptureFormat format) => format switch
    {
        CaptureFormat.Png => "png",
        CaptureFormat.WebP => "webp",
        _ => null,
    };

    public static string SuggestedName(string domain, DateTime local)
    {
        string stamp = local.ToString("yyyy-MM-dd HH.mm", System.Globalization.CultureInfo.InvariantCulture);
        string site = Clean(domain).Trim().Trim('.');
        return site.Length == 0 ? stamp : site + " " + stamp;
    }

    private static string Clean(string text)
    {
        char[] refused = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];
        var chars = text.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (char.IsControl(chars[i]) || Array.IndexOf(refused, chars[i]) >= 0) chars[i] = '-';
        return new string(chars);
    }
}
