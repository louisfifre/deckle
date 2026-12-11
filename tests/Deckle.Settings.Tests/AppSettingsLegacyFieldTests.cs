using System.Text.Json;
using Xunit;

namespace Deckle.Settings.Tests;

[Trait("Category", "regression")]
public sealed class AppSettingsLegacyFieldTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    [Fact]
    public void ASettingsFileStillCarryingTheRemovedAnimationsFieldLoadsAndKeepsTheOtherValues()
    {
        const string json = """{"overlay":{"enabled":false,"animations":false,"position":"TopCenter"}}""";

        var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);

        Assert.NotNull(settings);
        Assert.False(settings.Overlay.Enabled);
        Assert.Equal("TopCenter", settings.Overlay.Position);
    }

    [Fact]
    public void TheModelNoLongerDeclaresAnAnimationsSwitch()
    {
        Assert.Null(typeof(OverlaySettings).GetProperty("Animations"));
    }

    [Fact]
    public void ASettingsFileStillCarryingTheRemovedPasteSectionLoadsAndKeepsTheOtherValues()
    {
        const string json = """{"paste":{"autoPasteEnabled":true},"overlay":{"enabled":false,"position":"TopCenter"}}""";

        var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);

        Assert.NotNull(settings);
        Assert.False(settings.Overlay.Enabled);
        Assert.Equal("TopCenter", settings.Overlay.Position);
    }

    [Fact]
    public void TheModelNoLongerDeclaresAPasteSection()
    {
        Assert.Null(typeof(AppSettings).GetProperty("Paste"));
    }
}
