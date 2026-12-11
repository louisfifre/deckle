using System.Globalization;
using System.Resources;

namespace Deckle.Folders.Cli;

internal static class Wording
{
    private static readonly ResourceManager Catalog =
        new("Deckle.Folders.Cli.Strings.Wording", typeof(Wording).Assembly);

    public static string Get(string key) =>
        Catalog.GetString(key, CultureInfo.InvariantCulture)
        ?? throw new InvalidOperationException($"The wording key {key} is missing from Wording.resx.");

    public static string Format(string key, params object[] arguments) =>
        string.Format(CultureInfo.InvariantCulture, Get(key), arguments);
}
