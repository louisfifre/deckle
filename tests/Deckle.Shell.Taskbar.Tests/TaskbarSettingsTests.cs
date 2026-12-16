using System.Text.Json;
using Xunit;

namespace Deckle.Shell.Taskbar.Tests;

[Trait("Category", "unit")]
public sealed class TaskbarSettingsTests
{
    private static TaskbarSettings Read(string json)
        => JsonSerializer.Deserialize<TaskbarSettings>(json, TaskbarSettingsService.JsonOptions)!;

    [Fact]
    public void NothingIsChangedByDefault()
    {
        foreach (TaskbarSettings settings in new[] { new TaskbarSettings(), Read("{}") })
        {
            Assert.False(settings.ShowAllTrayIcons);
            Assert.Equal(TaskbarBackground.Native, settings.Background);
            Assert.False(settings.CompactTray);
            Assert.False(settings.CompactTaskButtons);
            Assert.False(settings.CompactClock);
            Assert.False(settings.StartMenuFullHeight);
            Assert.False(settings.WindowsKeyShowsTaskbar);
        }
    }

    [Fact]
    public void TheSettingsRoundTrip()
    {
        string json = JsonSerializer.Serialize(new TaskbarSettings
        {
            ShowAllTrayIcons = true,
            Background = TaskbarBackground.Transparent,
            CompactTray = true,
            TrayIconPitch = 30,
            CompactTaskButtons = true,
            TaskButtonPitch = 36,
            CompactClock = true,
            StartMenuFullHeight = true,
            WindowsKeyShowsTaskbar = true,
        }, TaskbarSettingsService.JsonOptions);

        TaskbarSettings read = Read(json);

        Assert.True(read.ShowAllTrayIcons);
        Assert.Equal(TaskbarBackground.Transparent, read.Background);
        Assert.True(read.CompactTray);
        Assert.Equal(30, read.TrayIconPitch);
        Assert.True(read.CompactTaskButtons);
        Assert.Equal(36, read.TaskButtonPitch);
        Assert.True(read.CompactClock);
        Assert.True(read.StartMenuFullHeight);
        Assert.True(read.WindowsKeyShowsTaskbar);
    }

    [Fact]
    public void TheStartMenuWidthIsWrittenAsItsNameWithItsValue()
    {
        string json = JsonSerializer.Serialize(new TaskbarSettings { StartMenuWidth = StartMenuWidth.Custom, StartMenuCustomWidth = 580 }, TaskbarSettingsService.JsonOptions);
        TaskbarSettings read = Read(json);

        Assert.Contains("\"startMenuWidth\": \"custom\"", json);
        Assert.Equal(StartMenuWidth.Custom, read.StartMenuWidth);
        Assert.Equal(580, read.StartMenuCustomWidth);
        Assert.Equal(StartMenuWidth.Native, Read("{}").StartMenuWidth);
    }

    [Fact]
    public void TheBackgroundIsWrittenAsItsName()
    {
        string json = JsonSerializer.Serialize(new TaskbarSettings { Background = TaskbarBackground.Transparent }, TaskbarSettingsService.JsonOptions);

        Assert.Contains("\"background\": \"transparent\"", json);
        Assert.Equal(TaskbarBackground.Transparent, Read("""{ "background": "transparent" }""").Background);
    }

    [Fact]
    public void AFileWithTheRemovedBlackBackgroundReadsAsTransparent()
    {
        TaskbarSettings settings = Read("""{ "background": "black", "compactTray": true }""");

        Assert.Equal(TaskbarBackground.Transparent, settings.Background);
        Assert.True(settings.CompactTray);
    }

    [Fact]
    public void AFileFromBeforeThePitchesKeepsTheCompactPitch()
    {
        TaskbarSettings settings = Read("""{ "compactTray": true, "compactTaskButtons": true }""");

        Assert.True(settings.CompactTray);
        Assert.True(settings.CompactTaskButtons);
        Assert.Equal(24, settings.TrayIconPitch);
        Assert.Equal(24, settings.TaskButtonPitch);
    }

    [Fact]
    public void KeysOfAnOlderFileAreIgnored()
    {
        TaskbarSettings settings = Read("""{ "enabled": true, "showAllTrayIcons": true, "clock": "Deckle" }""");

        Assert.True(settings.ShowAllTrayIcons);
    }
}
