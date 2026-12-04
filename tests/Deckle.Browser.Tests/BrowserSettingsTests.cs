using Xunit;

namespace Deckle.Browser.Tests;

// The browser's own settings and how history obeys the keep switch.
[Trait("Category", "unit")]
public sealed class BrowserSettingsTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-browser-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void HistoryIsKeptAndTrackingIsStrictByDefault()
    {
        var settings = new BrowserSettings();

        Assert.True(settings.KeepHistory);
        Assert.True(settings.StrictTracking);
        Assert.False(settings.Differs);
    }

    [Fact]
    public void AValueThatChangedRaisesChangedAndOneThatDidNotDoesNot()
    {
        var settings = new BrowserSettings();
        int raised = 0;
        settings.Changed += (_, _) => raised++;

        settings.KeepHistory = true;
        settings.KeepHistory = false;
        settings.StrictTracking = false;

        Assert.Equal(2, raised);
        Assert.True(settings.Differs);
    }

    [Fact]
    public void ResetBringsEveryValueBack()
    {
        var settings = new BrowserSettings { KeepHistory = false, StrictTracking = false };

        settings.Reset();

        Assert.True(settings.KeepHistory);
        Assert.True(settings.StrictTracking);
        Assert.False(settings.Differs);
    }

    [Fact]
    public void TheValuesComeBackFromTheFile()
    {
        string path = Path.Combine(_folder, "settings.json");
        BrowserSettingsStore.Save(new BrowserSettings { KeepHistory = false, StrictTracking = false }, path);

        BrowserSettings loaded = BrowserSettingsStore.Load(path);

        Assert.False(loaded.KeepHistory);
        Assert.False(loaded.StrictTracking);
    }

    [Fact]
    public void AValueAbsentFromTheFileKeepsItsDefault()
    {
        string path = Path.Combine(_folder, "settings.json");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, "{\"KeepHistory\":false}");

        BrowserSettings loaded = BrowserSettingsStore.Load(path);

        Assert.False(loaded.KeepHistory);
        Assert.True(loaded.StrictTracking);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    public void AMissingOrDamagedFileIsTheDefaults(string text)
    {
        string path = Path.Combine(_folder, "settings.json");
        Assert.False(BrowserSettingsStore.Load(path).Differs);

        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, text);

        Assert.False(BrowserSettingsStore.Load(path).Differs);
    }

    [Fact]
    public void HistoryThatIsNotKeptRecordsNothingNewAndKeepsWhatItHas()
    {
        var history = new History();
        history.Record("https://example.test/a", "Alpha", T0);

        history.IsRecording = false;
        bool recorded = history.Record("https://example.test/b", "Beta", T0);
        history.Retitle("https://example.test/a", "Changed");

        Assert.False(recorded);
        HistoryEntry entry = Assert.Single(history.Entries);
        Assert.Equal("Alpha", entry.Title);
        Assert.Empty(history.Suggest("beta"));
        Assert.Single(history.Suggest("alpha"));
    }

    [Fact]
    public void ClearingForgetsEveryPageAndTellsOnceWhenThereWasSomething()
    {
        var history = new History();
        history.Record("https://example.test/a", "Alpha", T0);
        int raised = 0;
        history.Changed += (_, _) => raised++;

        history.Clear();
        history.Clear();

        Assert.Equal(0, history.Count);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void ClearedHistorySavesAsAnEmptyFile()
    {
        string path = Path.Combine(_folder, "history.json");
        var history = new History();
        history.Record("https://example.test/a", "Alpha", T0);
        HistoryStore.Save(history, path);

        history.Clear();
        HistoryStore.Save(history, path);

        Assert.Equal(0, HistoryStore.Load(path).Count);
    }
}
