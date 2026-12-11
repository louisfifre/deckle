namespace Deckle.Browser;

public static class FilterLists
{
    public sealed record Source(string Name, Uri Address, string FileName, bool Trusted = false);

    public const string ResourcesName = "adblock-resources";

    public static IReadOnlyList<Source> Lists { get; } =
    [
        new("EasyList", new("https://easylist.to/easylist/easylist.txt"), "easylist.txt"),
        new("EasyPrivacy", new("https://easylist.to/easylist/easyprivacy.txt"), "easyprivacy.txt"),
        new("uBlock filters", new("https://ublockorigin.github.io/uAssets/filters/filters.txt"), "ublock-filters.txt", Trusted: true),
        new("uBlock quick fixes", new("https://ublockorigin.github.io/uAssets/filters/quick-fixes.txt"), "ublock-quick-fixes.txt", Trusted: true),
        new("uBlock privacy", new("https://ublockorigin.github.io/uAssets/filters/privacy.txt"), "ublock-privacy.txt", Trusted: true),
    ];

    public static Source Resources { get; } =
        new(ResourcesName, new("https://raw.githubusercontent.com/brave/adblock-resources/master/dist/resources.json"), "resources.json");

    // adblock-rust reads only uBlock Origin's old scriptlet format; current uBO ships ES modules

    public static Uri UboLatestRelease { get; } = new("https://api.github.com/repos/gorhill/uBlock/releases/latest");

    public const string UboTag = "1.77.4";

    public const string UboFolderName = "ubo-resources";

    public const string UboEntry = "js/resources/scriptlets.js";


    public static Uri UboAddress(string file, string tag = UboTag) =>
        new($"https://raw.githubusercontent.com/gorhill/uBlock/{tag}/src/{file}");

    public static string UboConvertedFileName(string tag = UboTag) => $"ubo-resources-{tag}.json";

    public static IEnumerable<Source> All => Lists.Append(Resources);

    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(4);

    public static bool IsStale(DateTimeOffset lastWrite, DateTimeOffset now) =>
        now - lastWrite > MaxAge;
}
