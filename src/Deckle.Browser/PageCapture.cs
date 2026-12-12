namespace Deckle.Browser;

/// <summary>What a capture of the page is saved as.</summary>
public enum CaptureFormat
{
    Png,
    WebP,
    Pdf,
}

/// <summary>How the engine produces a capture: a picture of the surface
/// (Page.captureScreenshot) or the engine's own print to PDF.</summary>
public enum CaptureMethod
{
    Screenshot,
    PrintToPdf,
}

// ─── Capturing the page: the pure rules ──────────────────────────────────────
//
// Ctrl+Shift+S and the capture button save the whole page, in the format the
// person picks in the save dialog (Louis, 2026-12-04: "Sur l'exportation on
// laisse choisir ? Entre un format autre que PDF (format ouvert qui existe) et
// image PNG, ou WebP si c'est plus optimisé"). The dialog offers PNG first
// (the default), then WebP, then PDF. What the window does with the engine is
// in the views; the choices that need no engine are here.
public static class PageCapture
{
    /// <summary>The extensions of the formats, in the order the dialog lists them.</summary>
    public static IReadOnlyList<(CaptureFormat Format, string Extension)> Formats { get; } =
    [
        (CaptureFormat.Png, ".png"),
        (CaptureFormat.WebP, ".webp"),
        (CaptureFormat.Pdf, ".pdf"),
    ];

    /// <summary>The format a chosen file's extension names (any case); null for another extension.</summary>
    public static CaptureFormat? FormatOf(string extension)
    {
        foreach ((CaptureFormat format, string known) in Formats)
            if (string.Equals(extension, known, StringComparison.OrdinalIgnoreCase)) return format;
        return null;
    }

    /// <summary>The way to produce a format: the PDF is printed, the images are screenshots.</summary>
    public static CaptureMethod MethodOf(CaptureFormat format) =>
        format == CaptureFormat.Pdf ? CaptureMethod.PrintToPdf : CaptureMethod.Screenshot;

    /// <summary>The method for a chosen extension; null when it is none of the formats.</summary>
    public static CaptureMethod? MethodOfExtension(string extension) =>
        FormatOf(extension) is { } format ? MethodOf(format) : null;

    /// <summary>The DevTools format name of an image format ("png", "webp"); null for the PDF.</summary>
    public static string? ScreenshotFormatName(CaptureFormat format) => format switch
    {
        CaptureFormat.Png => "png",
        CaptureFormat.WebP => "webp",
        _ => null,
    };

    /// <summary>The name suggested in the dialog, without extension: the site's domain, a space, then the local
    /// date and time ("example.com 2026-12-04 15.42"; no colon, which Windows refuses). A blank page has no
    /// domain: the name is the date and time alone. Every character Windows refuses in a name becomes a dash.</summary>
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
