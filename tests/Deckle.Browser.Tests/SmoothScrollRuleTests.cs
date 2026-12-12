using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class SmoothScrollRuleTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-browser-scroll-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void ScrollingIsFlattenedUnlessTheSwitchAndTheSystemBothAllowAnimation(bool switchOn, bool systemAnimations, bool flattened)
    {
        Assert.Equal(flattened, SmoothScrollRule.Flatten(switchOn, systemAnimations));
    }

    [Fact]
    public void SitesDoNotScrollSmoothlyByDefault()
    {
        var settings = new BrowserSettings();

        Assert.False(settings.SmoothScrolling);
        Assert.False(settings.Differs);
        settings.SmoothScrolling = true;
        Assert.True(settings.Differs);
        settings.Reset();
        Assert.False(settings.SmoothScrolling);
    }

    [Fact]
    public void TheSwitchIsSavedAndLoaded()
    {
        string path = Path.Combine(_folder, "settings.json");
        BrowserSettingsStore.Save(new BrowserSettings { SmoothScrolling = true }, path);

        Assert.True(BrowserSettingsStore.Load(path).SmoothScrolling);
    }

    [Fact]
    public void AFileSavedBeforeTheSwitchExistedKeepsItsDefault()
    {
        string path = Path.Combine(_folder, "settings.json");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, "{\"KeepHistory\":false}");

        BrowserSettings loaded = BrowserSettingsStore.Load(path);

        Assert.False(loaded.KeepHistory);
        Assert.False(loaded.SmoothScrolling);
    }
}
