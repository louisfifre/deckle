using Xunit;

namespace Deckle.Browser.Tests;

// The sites where the person turned the ad blocker off.
[Trait("Category", "unit")]
public sealed class BlockerOffSitesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-browser-blocker-off-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Fact]
    public void TheBlockerIsOnUntilTurnedOff()
    {
        Assert.False(new BlockerOffSites().IsOff("https://www.example.com/page"));
    }

    [Fact]
    public void TurningItOffCoversTheWholeSiteAndNoOther()
    {
        var store = new BlockerOffSites();
        Assert.True(store.Set("https://www.example.com/page", off: true));

        Assert.True(store.IsOff("https://www.example.com/other"));
        Assert.True(store.IsOff("http://m.example.com/"));
        Assert.False(store.IsOff("https://example.org/"));
        Assert.False(store.IsOff("https://notexample.com/"));
    }

    [Fact]
    public void TurningItBackOnRestoresTheBlocker()
    {
        var store = new BlockerOffSites();
        store.Set("https://www.example.com/", off: true);
        store.Set("https://example.com/", off: false);

        Assert.False(store.IsOff("https://www.example.com/"));
        Assert.Equal(0, store.Count);
    }

    [Theory]
    [InlineData("about:blank")]
    [InlineData("file:///C:/Code/page.html")]
    [InlineData("")]
    [InlineData("not an address")]
    public void AnAddressWithoutASiteIsNeverTurnedOff(string address)
    {
        var store = new BlockerOffSites();
        Assert.False(store.Set(address, off: true));
        Assert.False(store.IsOff(address));
    }

    [Fact]
    public void TheListSurvivesASaveAndALoad()
    {
        string path = Path.Combine(_folder, "blocker-off.json");
        var store = new BlockerOffSites();
        store.Set("https://www.example.com/", off: true);
        store.Save(path);

        BlockerOffSites loaded = BlockerOffSites.Load(path);
        Assert.True(loaded.IsOff("https://example.com/"));
        Assert.Equal(1, loaded.Count);
    }

    [Fact]
    public void ACorruptOrMissingFileIsAnEmptyList()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "blocker-off.json");
        File.WriteAllText(path, "{ not json");

        Assert.Equal(0, BlockerOffSites.Load(path).Count);
        Assert.Equal(0, BlockerOffSites.Load(Path.Combine(_folder, "missing.json")).Count);
    }

    [Fact]
    public void ACorruptListIsReportedAndAMissingOneIsNot()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "blocker-off.json");
        File.WriteAllText(path, "{ not json");

        BlockerOffSites.Load(path, out string? corrupt);
        BlockerOffSites.Load(Path.Combine(_folder, "missing.json"), out string? missing);

        Assert.NotNull(corrupt);
        Assert.Null(missing);
    }
}
