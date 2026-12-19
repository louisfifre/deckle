namespace Deckle.Browser;

public static class SiteName
{
    public static string Display(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri) return "";
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return "";
        return RegistrableDomain.Of(uri.IdnHost);
    }

    public static bool IsNotSecure(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttp;
}
