using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

/// <summary>An estimate of the lines a text needs at the width of its box, to say when it may overlap what follows.</summary>
internal static partial class TextFit
{
    private const double ProportionalWidth = 0.5, MonospaceWidth = 0.6, LineHeight = 1.33, Tolerance = 1.1;

    [GeneratedRegex("mono|consolas|courier|code|menlo", RegexOptions.IgnoreCase)]
    private static partial Regex Monospace();

    public static string? Warning(JsonObject text)
    {
        if (Workspace.Str(text["type"]) != "text" || ComponentInstance.IsGlyphText(text)) return null;
        if (Workspace.Str(text["growType"]) is "auto-width" or "auto-height") return null;
        var (width, height) = (text["width"]?.GetValue<double>() ?? 0, text["height"]?.GetValue<double>() ?? 0);
        var leaves = ComponentInstance.Leaves(text).ToList();
        if (width <= 0 || leaves.Count == 0) return null;

        var size = leaves.Max(l => double.TryParse(Workspace.Str(l["fontSize"]), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : Draw.DefaultFontSize);
        var glyph = size * (Monospace().IsMatch(Workspace.Str(leaves[0]["fontFamily"]) ?? "") ? MonospaceWidth : ProportionalWidth);
        var lines = string.Concat(leaves.Select(l => Workspace.Str(l["text"]) ?? "")).Split('\n').Sum(paragraph => Lines(paragraph, width * Tolerance, glyph));
        var lineHeight = size * LineHeight;
        if (lines <= Math.Max(1, Math.Floor((height + 0.01) / lineHeight))) return null;
        return $"text {Workspace.Q(Workspace.Str(text["name"]) ?? "")} may need about {lines} lines (about {Math.Round(lines * lineHeight)} px); its box is {Workspace.Num(height)} px high";
    }

    private static int Lines(string paragraph, double width, double glyph)
    {
        var lines = 1;
        var used = 0.0;
        foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var length = word.Length * glyph;
            if (used > 0 && used + glyph + length <= width) used += glyph + length;
            else
            {
                if (used > 0) lines++;
                used = length;
            }
            if (length > width)
            {
                lines += (int)Math.Floor((length - 0.01) / width);
                used = length % width;
            }
        }
        return lines;
    }
}
