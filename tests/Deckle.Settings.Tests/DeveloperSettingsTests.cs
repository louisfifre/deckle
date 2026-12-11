using System.Text.Json;
using Xunit;

namespace Deckle.Settings.Tests;

[Trait("Category", "unit")]
public sealed class DeveloperSettingsTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    [Fact]
    public void DeveloperModeIsOffByDefault()
    {
        Assert.False(new AppSettings().Developer.DeveloperMode);
    }

    [Fact]
    public void AFileWrittenBeforeTheSettingExistedLoadsWithDeveloperModeOff()
    {
        var loaded = JsonSerializer.Deserialize<AppSettings>("""{"appearance":{"theme":"Dark"}}""", Options)!;

        Assert.False(loaded.Developer.DeveloperMode);
    }

    [Fact]
    public void AFileThatStillCarriesThePlaygroundSwitchLoadsWithDeveloperModeOff()
    {
        var loaded = JsonSerializer.Deserialize<AppSettings>(
            """{"developer":{"showPlayground":true}}""", Options)!;

        Assert.False(loaded.Developer.DeveloperMode);
    }

    [Fact]
    public void DeveloperModeSurvivesASaveAndALoad()
    {
        var settings = new AppSettings();
        settings.Developer.DeveloperMode = true;

        var loaded = JsonSerializer.Deserialize<AppSettings>(
            JsonSerializer.Serialize(settings, Options), Options)!;

        Assert.True(loaded.Developer.DeveloperMode);
    }
}
