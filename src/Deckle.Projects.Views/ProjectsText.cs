using System.Globalization;
using Deckle.Localization;

namespace Deckle.Projects.Views;

internal static class ProjectsText
{
    private const string Library = "Deckle.Projects.Views";

    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("en-US");

    public static string Get(string key) => Loc.GetFrom(Library, key);

    public static string Format(string key, params object?[] args) =>
        string.Format(Culture, Get(key), args);
}
