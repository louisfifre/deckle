using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Deckle.Browser;

public readonly record struct CaptionColour(byte R, byte G, byte B)
{
    private static readonly Regex Function = new(
        @"^rgba?\(\s*(\d{1,3})[\s,]+(\d{1,3})[\s,]+(\d{1,3})\s*(?:[,/]\s*([\d.]+%?)\s*)?\)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public double Luminance => 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);

    public double ContrastWith(CaptionColour other)
    {
        double a = Luminance, b = other.Luminance;
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    public CaptionColour Foreground
    {
        get
        {
            var white = new CaptionColour(255, 255, 255);
            var black = new CaptionColour(0, 0, 0);
            return ContrastWith(white) >= ContrastWith(black) ? white : black;
        }
    }

    public CaptionColour Hover => Mix(Foreground, 0.12);

    public CaptionColour Pressed => Mix(Foreground, 0.2);

    private CaptionColour Mix(CaptionColour to, double amount) => new(
        (byte)Math.Round(R + (to.R - R) * amount),
        (byte)Math.Round(G + (to.G - G) * amount),
        (byte)Math.Round(B + (to.B - B) * amount));

    private static double Linear(byte channel)
    {
        double c = channel / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    public static CaptionColour? Parse(string? css)
    {
        if (string.IsNullOrWhiteSpace(css)) return null;
        string text = css.Trim();
        if (text.StartsWith('#'))
        {
            string hex = text[1..];
            if (hex.Length == 3) hex = string.Concat(hex.Select(c => new string(c, 2)));
            if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value))
                return null;
            return new CaptionColour((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        }
        Match match = Function.Match(text);
        if (!match.Success) return null;
        int r = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        int g = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        int b = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        if (r > 255 || g > 255 || b > 255) return null;
        if (match.Groups[4].Success)
        {
            string alpha = match.Groups[4].Value;
            bool percent = alpha.EndsWith('%');
            if (!double.TryParse(alpha.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out double a)) return null;
            if (percent) a /= 100;
            if (a <= 0) return null;
        }
        return new CaptionColour((byte)r, (byte)g, (byte)b);
    }

}

public static class CaptionPage
{
    public const string ReadScript =
        "(()=>{let theme='';for(const m of document.querySelectorAll('meta[name=\"theme-color\"]')){"
        + "if(!m.media||matchMedia(m.media).matches){theme=m.content;break}}"
        + "const bg=e=>e?getComputedStyle(e).backgroundColor:'';"
        + "return {theme:theme,body:bg(document.body),html:bg(document.documentElement)}})()";

    public static CaptionColour? Read(string? scriptResult)
    {
        if (string.IsNullOrWhiteSpace(scriptResult)) return null;
        try
        {
            using JsonDocument document = JsonDocument.Parse(scriptResult);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            foreach (string name in new[] { "theme", "body", "html" })
            {
                if (document.RootElement.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                    && CaptionColour.Parse(value.GetString()) is { } colour)
                    return colour;
            }
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
