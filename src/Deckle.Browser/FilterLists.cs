namespace Deckle.Browser;

// The filter lists the ad blocker is built from, where they come from and when
// the copy kept on disk is too old. The browser fetching its own lists is the
// one network use the browser makes for itself; nothing visited is involved.
public static class FilterLists
{
    /// <summary>One source: its name (what a log line says), its address and the
    /// file it is kept in, under the browser module's Filters folder.</summary>
    public sealed record Source(string Name, Uri Address, string FileName, bool Trusted = false);

    public const string ResourcesName = "adblock-resources";

    /// <summary>The filter lists, in the order they are read into the engine.</summary>
    public static IReadOnlyList<Source> Lists { get; } =
    [
        new("EasyList", new("https://easylist.to/easylist/easylist.txt"), "easylist.txt"),
        new("EasyPrivacy", new("https://easylist.to/easylist/easyprivacy.txt"), "easyprivacy.txt"),
        new("uBlock filters", new("https://ublockorigin.github.io/uAssets/filters/filters.txt"), "ublock-filters.txt", Trusted: true),
        new("uBlock quick fixes", new("https://ublockorigin.github.io/uAssets/filters/quick-fixes.txt"), "ublock-quick-fixes.txt", Trusted: true),
        new("uBlock privacy", new("https://ublockorigin.github.io/uAssets/filters/privacy.txt"), "ublock-privacy.txt", Trusted: true),
    ];

    /// <summary>Brave's scriptlets and redirect resources, the JSON the engine reads
    /// with <c>use_resources</c>.</summary>
    public static Source Resources { get; } =
        new(ResourcesName, new("https://raw.githubusercontent.com/brave/adblock-resources/master/dist/resources.json"), "resources.json");

    // ── uBlock Origin's scriptlets ───────────────────────────────────────────
    //
    // adblock-rust reads only uBO's old scriptlet format; current uBO keeps its
    // scriptlets as ES modules. They are fetched at one release tag and turned
    // into the engine's resources by the browser's own web engine (the views'
    // converter). A tag's files never change, so what is refreshed is the tag:
    // every MaxAge the latest release is asked of GitHub (UboRelease), and a
    // newer one has its modules fetched by following their imports.

    /// <summary>Where the latest uBlock Origin release is asked.</summary>
    public static Uri UboLatestRelease { get; } = new("https://api.github.com/repos/gorhill/uBlock/releases/latest");

    /// <summary>The uBlock Origin release fetched first, while none is kept.</summary>
    public const string UboTag = "1.77.4";

    /// <summary>The folder (under Filters) holding the modules, laid out as in uBO's
    /// <c>src</c> so that their relative imports resolve.</summary>
    public const string UboFolderName = "ubo-resources";

    /// <summary>The module the converter imports, relative to the folder.</summary>
    public const string UboEntry = "js/resources/scriptlets.js";


    /// <summary>Where one module is fetched from, at a tag.</summary>
    public static Uri UboAddress(string file, string tag = UboTag) =>
        new($"https://raw.githubusercontent.com/gorhill/uBlock/{tag}/src/{file}");

    /// <summary>The file, in Filters, that keeps the converted resources of one tag.</summary>
    public static string UboConvertedFileName(string tag = UboTag) => $"ubo-resources-{tag}.json";

    /// <summary>Every source, lists then resources.</summary>
    public static IEnumerable<Source> All => Lists.Append(Resources);

    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(4);

    /// <summary>True when a file last written at <paramref name="lastWrite"/> is older
    /// than four days at <paramref name="now"/>. A write dated in the future is not stale.</summary>
    public static bool IsStale(DateTimeOffset lastWrite, DateTimeOffset now) =>
        now - lastWrite > MaxAge;
}
