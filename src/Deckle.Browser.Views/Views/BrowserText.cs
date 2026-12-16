using Deckle.Localization;

namespace Deckle.Browser.Views;

internal static class BrowserText
{
    private const string Library = "Deckle.Browser.Views";

    public static string Get(string key) => Loc.GetFrom(Library, key);
}
