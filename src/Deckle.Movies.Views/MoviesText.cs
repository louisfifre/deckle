using System.Globalization;
using Deckle.Localization;

namespace Deckle.Movies.Views;

// Deckle Movies' strings read from code, out of this library's own catalog
// (Strings/en-US/Resources.resw). XAML reads the same catalog through x:Uid.
internal static class MoviesText
{
    private const string Library = "Deckle.Movies.Views";

    // Numbers follow the user's regional format, as File Explorer's do.
    public static CultureInfo Culture => CultureInfo.CurrentCulture;

    public static string Get(string key) => Loc.GetFrom(Library, key);

    public static string Format(string key, params object?[] args) =>
        string.Format(Culture, Get(key), args);
}
