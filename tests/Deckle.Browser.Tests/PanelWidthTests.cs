using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class PanelWidthTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-browser-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(100, 240)]
    [InlineData(240, 240)]
    [InlineData(333, 333)]
    [InlineData(480, 480)]
    [InlineData(900, 480)]
    [InlineData(double.NaN, 300)]
    public void AWidthStaysWithinTheBounds(double asked, double expected) =>
        Assert.Equal(expected, PanelWidth.Clamp(asked));

    [Fact]
    public void ANewSessionHasTheDefaultWidth() =>
        Assert.Equal(PanelWidth.Default, new BrowserSession().PanelWidth);

    [Fact]
    public void TheWidthSurvivesASaveAndIsClamped()
    {
        var s = new BrowserSession { PanelWidth = 400 };
        string path = Path.Combine(_folder, "session.json");
        SessionStore.Save(s, path);
        Assert.Equal(400, SessionStore.Load(path).PanelWidth);

        s.PanelWidth = 5000;
        SessionStore.Save(s, path);
        Assert.Equal(PanelWidth.Max, SessionStore.Load(path).PanelWidth);
    }

    [Fact]
    public void ASessionFileSavedBeforeTheWidthStillLoadsWithTheDefault()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "session.json");
        File.WriteAllText(path, """{"Pinned":[],"Tabs":[{"Url":"https://a.test/","Title":"A"}],"SelectedIndex":0}""");
        BrowserSession loaded = SessionStore.Load(path, out bool setAside);
        Assert.False(setAside);
        Assert.Equal(PanelWidth.Default, loaded.PanelWidth);
        Assert.Single(loaded.Tabs);
    }
}
