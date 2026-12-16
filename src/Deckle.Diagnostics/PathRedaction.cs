using System.Collections.Immutable;

namespace Deckle.Diagnostics;

public static class PathRedaction
{
    public const string UserProfileToken = "%USERPROFILE%";
    public const string DataRootToken = "%DECKLE_DATA%";

    private static readonly string s_profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static ImmutableArray<(string Root, string Token)> s_added = ImmutableArray<(string, string)>.Empty;

    public static void AddRoot(string token, string root)
    {
        if (string.IsNullOrWhiteSpace(token) || !IsUsableRoot(root)) return;
        string trimmed = TrimTrailingSeparators(root);
        ImmutableInterlocked.Update(ref s_added, current =>
            current.Any(r => string.Equals(r.Root, trimmed, StringComparison.OrdinalIgnoreCase))
                ? current
                : current.Add((trimmed, token)));
    }

    public static string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        string result = text;
        foreach ((string root, string token) in s_added)
            result = Replace(result, root, token);

        string profile = s_profile;
        if (IsUsableRoot(profile))
            result = Replace(result, TrimTrailingSeparators(profile), UserProfileToken);
        return result;
    }

    internal static void ResetRoots() => s_added = ImmutableArray<(string, string)>.Empty;

    private static bool IsUsableRoot(string? root)
        => !string.IsNullOrWhiteSpace(root) && TrimTrailingSeparators(root).Length >= 4;

    private static string TrimTrailingSeparators(string root)
        => root.TrimEnd('\\', '/');

    private static string Replace(string text, string root, string token)
    {
        int copied = 0;
        int search = 0;
        System.Text.StringBuilder? built = null;
        while (true)
        {
            int at = text.IndexOf(root, search, StringComparison.OrdinalIgnoreCase);
            if (at < 0) break;

            int end = at + root.Length;
            search = end;
            if (end < text.Length && char.IsLetterOrDigit(text[end])) continue;

            built ??= new System.Text.StringBuilder(text.Length);
            built.Append(text, copied, at - copied).Append(token);
            copied = end;
        }

        if (built is null) return text;
        built.Append(text, copied, text.Length - copied);
        return built.ToString();
    }
}
