using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class InstalledAppsTests : IDisposable
{
    private const string Exe = @"C:\Code\DeckleBrowser.exe";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-installed-apps-" + Guid.NewGuid().ToString("N"));

    public InstalledAppsTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    private string Link(string name)
    {
        string path = Path.Combine(_folder, name + ".lnk");
        File.WriteAllText(path, "");
        return path;
    }

    [Fact]
    public void TheArgumentsOfTheInstallComeBackAsTheAddress()
    {
        var address = new Uri("https://example.com:8443/#/dashboard");

        Assert.Equal(address, WebApps.AddressFromShortcut(Exe, WebApps.ShortcutArguments(address), Exe));
    }

    [Fact]
    public void ALinkOfAnotherProgramIsNoApp()
    {
        Assert.Null(WebApps.AddressFromShortcut(@"C:\Code\Other.exe", "--app \"https://example.com/\"", Exe));
        Assert.Null(WebApps.AddressFromShortcut(Exe, "", Exe));
        Assert.Null(WebApps.AddressFromShortcut(Exe, "--app \"file:///C:/Code/run.bat\"", Exe));
    }

    [Fact]
    public void TheTargetIsComparedWithoutCase()
    {
        Assert.NotNull(WebApps.AddressFromShortcut(@"C:\Code\DECKLEBROWSER.exe", "--app https://example.com/", Exe));
    }

    [Fact]
    public void OnlyTheLinksOfTheAppsAreListedByName()
    {
        string zeta = Link("Zeta");
        string alpha = Link("alpha");
        string other = Link("Notepad");
        string broken = Link("Broken");
        File.WriteAllText(Path.Combine(_folder, "notes.txt"), "");
        var links = new Dictionary<string, (string, string)>
        {
            [zeta] = (Exe, WebApps.ShortcutArguments(new Uri("https://zeta.example/"))),
            [alpha] = (Exe, WebApps.ShortcutArguments(new Uri("https://alpha.example/"))),
            [other] = (@"C:\Code\notepad.exe", ""),
        };

        IReadOnlyList<InstalledApp> apps = InstalledApps.Read(_folder, Exe, path => links.TryGetValue(path, out var link) ? link : null);

        Assert.Equal(["alpha", "Zeta"], apps.Select(a => a.Name));
        Assert.Equal(new Uri("https://alpha.example/"), apps[0].Address);
        Assert.Equal(alpha, apps[0].LinkPath);
        Assert.DoesNotContain(apps, a => a.LinkPath == broken);
    }

    [Fact]
    public void ALinkRemovedByHandIsNoLongerListed()
    {
        string lnk = Link("Gone");
        (string, string) app = (Exe, WebApps.ShortcutArguments(new Uri("https://gone.example/")));
        Assert.Single(InstalledApps.Read(_folder, Exe, _ => app));

        File.Delete(lnk);

        Assert.Empty(InstalledApps.Read(_folder, Exe, _ => app));
    }

    [Fact]
    public void AMissingFolderListsNothing() =>
        Assert.Empty(InstalledApps.Read(Path.Combine(_folder, "none"), Exe, _ => null));

    [Theory]
    [InlineData("  Mail  ", "Mail")]
    [InlineData("a/b", "a b")]
    public void ANameIsMadeAFileName(string typed, string expected) =>
        Assert.Equal(expected, WebApps.ValidShortcutName(typed));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("...")]
    [InlineData("con")]
    [InlineData("NUL.txt")]
    [InlineData("lpt3")]
    public void AnEmptyOrReservedNameIsRefused(string typed) =>
        Assert.Null(WebApps.ValidShortcutName(typed));

    [Theory]
    [InlineData("--app \"https://example.com/a b\"", new[] { "--app", "https://example.com/a b" })]
    [InlineData("  --app   https://example.com/  ", new[] { "--app", "https://example.com/" })]
    [InlineData("", new string[0])]
    public void TheArgumentsAreSplitAtSpacesOutsideQuotes(string arguments, string[] expected) =>
        Assert.Equal(expected, WebApps.SplitArguments(arguments));
}
