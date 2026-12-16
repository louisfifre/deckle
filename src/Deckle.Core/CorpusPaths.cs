using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Deckle.Core;

public static class CorpusPaths
{
    private static Func<string?> _storageDirectoryOverride = static () => null;

    public static void ConfigureStorageDirectoryOverride(Func<string?> getter)
    {
        _storageDirectoryOverride = getter ?? throw new ArgumentNullException(nameof(getter));
    }

    public static string GetDirectoryPath()
    {
        string? custom = _storageDirectoryOverride();
        if (!string.IsNullOrWhiteSpace(custom))
            return custom;

        return AppPaths.TelemetryDirectory;
    }

    public static string Slugify(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "unnamed";

        string lowered = name.ToLowerInvariant();
        string decomposed = lowered.Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }

        string stripped = sb.ToString().Normalize(NormalizationForm.FormC);
        string replaced = Regex.Replace(stripped, @"[^a-z0-9]+", "-");
        string trimmed = replaced.Trim('-');
        return string.IsNullOrEmpty(trimmed) ? "unnamed" : trimmed;
    }

    public static string Sanitize(string s)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars())
            s = s.Replace(invalid, '-');
        return s;
    }
}
