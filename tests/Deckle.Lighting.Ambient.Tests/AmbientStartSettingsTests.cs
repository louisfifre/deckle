using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[Trait("Category", "unit")]
public sealed class AmbientStartSettingsTests
{
    [Fact]
    public void UnchangedStartSettingsNameNothing()
    {
        var settings = new AmbientSettings();

        var started = AmbientStartSettings.From(settings);
        settings.SmoothingAlpha = 0.5;

        Assert.Equal("", started.ChangedSettings(AmbientStartSettings.From(settings)));
    }

    [Fact]
    public void TheMonitorIsNamedWhenItChanges()
    {
        var settings = new AmbientSettings();
        var started = AmbientStartSettings.From(settings);

        settings.SelectedMonitorDeviceName = @"\\.\DISPLAY2";

        Assert.Equal(
            "SelectedMonitorDeviceName",
            started.ChangedSettings(AmbientStartSettings.From(settings)));
    }

    [Fact]
    public void AZonePickDoesNotRestartTheRun()
    {
        var settings = new AmbientSettings();
        var started = AmbientStartSettings.From(settings);

        settings.LightZones = new Dictionary<string, LightZone> { ["1"] = LightZone.Left };

        Assert.Equal("", started.ChangedSettings(AmbientStartSettings.From(settings)));
    }
}
