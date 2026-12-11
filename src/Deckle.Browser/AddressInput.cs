namespace Deckle.Browser;

public static class AddressInput
{
    private static readonly string[] OpenSchemes = ["http", "https", "file", "about"];

    public static Uri? Resolve(string typed, SearchEngines? engines = null)
    {
        string text = (typed ?? "").Trim();
        if (text.Length == 0) return null;

        if (HasOpenScheme(text, out Uri? explicitUri)) return explicitUri;
        if (LooksLikeHost(text) && Uri.TryCreate("https://" + text, UriKind.Absolute, out Uri? host)) return host;

        return (engines ?? new SearchEngines()).AddressFor(text);
    }

    private static bool HasOpenScheme(string text, out Uri? uri)
    {
        uri = null;
        int colon = text.IndexOf(':');
        if (colon <= 0) return false;
        string scheme = text[..colon];
        if (!OpenSchemes.Contains(scheme, StringComparer.OrdinalIgnoreCase)) return false;
        return Uri.TryCreate(text, UriKind.Absolute, out uri);
    }

    private static bool LooksLikeHost(string text)
    {
        if (text.Any(char.IsWhiteSpace)) return false;
        int end = text.IndexOfAny(['/', '?', '#']);
        string authority = end < 0 ? text : text[..end];
        if (authority.Length == 0) return false;

        string host = authority;
        int colon = authority.LastIndexOf(':');
        if (colon >= 0)
        {
            string port = authority[(colon + 1)..];
            if (port.Length == 0 || !port.All(char.IsAsciiDigit)) return false;
            host = authority[..colon];
        }
        if (host.Length == 0) return false;

        return host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || (host.Contains('.') && !host.StartsWith('.') && !host.EndsWith('.'));
    }
}
