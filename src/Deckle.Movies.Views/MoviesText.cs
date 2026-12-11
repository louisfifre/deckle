using System.Globalization;
using Deckle.Localization;

namespace Deckle.Movies.Views;

internal static class MoviesText
{
    private const string Library = "Deckle.Movies.Views";

    public static CultureInfo Culture => CultureInfo.CurrentCulture;

    public static string Get(string key) => Loc.GetFrom(Library, key);

    public static string Format(string key, params object?[] args) =>
        string.Format(Culture, Get(key), args);
}
