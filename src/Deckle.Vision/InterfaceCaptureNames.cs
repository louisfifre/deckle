using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Deckle.Vision;

public static partial class InterfaceCaptureNames
{
    public const string FileExtension = ".png";
    public const string IndexFileName = "index.json";

    public static string FolderName(DateTimeOffset startedAt)
        => startedAt.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);

    public static string PageSlug(string pageTag)
    {
        string typeName = pageTag.Split(',')[0].Trim();
        int dot = typeName.LastIndexOf('.');
        if (dot >= 0) typeName = typeName[(dot + 1)..];
        if (typeName.Length > "Page".Length && typeName.EndsWith("Page", StringComparison.Ordinal))
            typeName = typeName[..^"Page".Length];
        return Slug(typeName);
    }

    public static string Slug(string text)
    {
        string split = WordBoundary().Replace(text, "-");
        var builder = new StringBuilder(split.Length);
        bool pendingHyphen = false;
        foreach (char c in split.Normalize(NormalizationForm.FormD))
        {
            if (char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (c < 128 && char.IsLetterOrDigit(c))
            {
                if (pendingHyphen && builder.Length > 0) builder.Append('-');
                builder.Append(char.ToLowerInvariant(c));
                pendingHyphen = false;
            }
            else
            {
                pendingHyphen = true;
            }
        }
        return builder.Length == 0 ? "window" : builder.ToString();
    }

    public static string BaseName(string window, string? page)
        => page is null ? Slug(window) : $"{Slug(window)}-{page}";

    public static string Unique(string baseName, ISet<string> taken)
    {
        string name = baseName;
        for (int n = 2; !taken.Add(name); n++)
            name = $"{baseName}-{n}";
        return name;
    }

    [GeneratedRegex(@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex WordBoundary();
}
