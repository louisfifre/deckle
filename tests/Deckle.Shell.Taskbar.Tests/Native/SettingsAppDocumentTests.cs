using System.Text.Json;
using Xunit;

namespace Deckle.Shell.Taskbar.Tests;

[Trait("Category", "unit")]
public sealed class SettingsAppDocumentTests
{
    private static JsonElement[] Rules(TaskbarCustomization customization)
    {
        using JsonDocument document = JsonDocument.Parse(TaskbarDocumentBuilder.BuildSettingsApp(customization));
        return [.. document.RootElement.GetProperty("rules").EnumerateArray().Select(rule => rule.Clone())];
    }

    // The value is one the engine makes itself (native materials/host_blur_brush.h
    // reads it): a tint per theme, and what a window without the focus shows.
    [Theory]
    [InlineData(true, "unfocused=keep")]
    [InlineData(false, "unfocused=flat")]
    public void AcrylicIsTheEnginesBlurBrushOnThePageThatFillsTheWindow(bool keepBlur, string unfocused)
    {
        var customization = new TaskbarCustomization { WindowsApps = new WindowsAppCustomization(keepBlur) };

        JsonElement rule = Assert.Single(Rules(customization));

        Assert.Equal(TaskbarDocumentBuilder.SettingsAppBackgroundId, rule.GetProperty("id").GetString());
        Assert.Equal("SystemSettings.View.RootPage", rule.GetProperty("target").GetString());
        Assert.Equal("Background", rule.GetProperty("property").GetString());
        string value = rule.GetProperty("value").GetString()!;
        Assert.StartsWith("@host-blur ", value);
        Assert.Contains(" tint=#", value);
        Assert.Contains(" tint-light=#", value);
        Assert.EndsWith(unfocused, value);
    }

    [Fact]
    public void TheAppsOwnBackgroundBuildsAnEmptyDocumentThatRestoresEverything()
    {
        Assert.Empty(Rules(new TaskbarCustomization()));
    }

    // The app's document carries nothing of the taskbar, and the taskbar's nothing of the app.
    [Fact]
    public void TheTaskbarAndTheAppEachGetOnlyTheirOwnRules()
    {
        var both = new TaskbarCustomization
        {
            Background = TaskbarBackground.Transparent,
            WindowsApps = new WindowsAppCustomization(KeepBlurWhenInactive: true),
        };

        Assert.Single(Rules(both));
        Assert.DoesNotContain(TaskbarDocumentBuilder.Rules(both), rule => rule.Id.StartsWith("windowsApps.", StringComparison.Ordinal));
        Assert.True(both.CustomizesExplorer);
        Assert.True(both.CustomizesWindowsApps);
        Assert.False(new TaskbarCustomization { Background = TaskbarBackground.Transparent }.CustomizesWindowsApps);
    }

    // XAML Diagnostics in the Settings app make it fail fast on its Background page
    // (native xamldiag/window_roots.h), so no app is read through them. The numbers
    // are what the DLL reads in the inject message (native engine.h, ElementSource).
    [Fact]
    public void AnAppIsReadFromItsWindowsAndTheShellThroughTheTreeWatcher()
    {
        Assert.Equal(TaskbarElementSource.WindowRoots, TaskbarTarget.SettingsApp.ElementSource);
        Assert.Equal(TaskbarElementSource.WindowRoots, TaskbarTarget.App("AnyApp").ElementSource);
        Assert.Equal(TaskbarElementSource.TreeWatcher, TaskbarTarget.Explorer.ElementSource);
        Assert.Equal(TaskbarElementSource.TreeWatcher, TaskbarTarget.StartMenu.ElementSource);
        Assert.Equal(0, (int)TaskbarElementSource.TreeWatcher);
        Assert.Equal(1, (int)TaskbarElementSource.WindowRoots);
    }

    [Fact]
    public void TheSettingsMapOntoTheCustomization()
    {
        var off = TaskbarCustomization.From(new TaskbarSettings(), verticalBar: true);
        var keep = TaskbarCustomization.From(
            new TaskbarSettings { WindowsAppBackground = WindowsAppBackground.Acrylic }, verticalBar: true);
        var flat = TaskbarCustomization.From(
            new TaskbarSettings { WindowsAppBackground = WindowsAppBackground.Acrylic, KeepBlurOnInactiveWindows = false }, verticalBar: true);

        Assert.Null(off.WindowsApps);
        Assert.True(keep.WindowsApps!.KeepBlurWhenInactive);
        Assert.False(flat.WindowsApps!.KeepBlurWhenInactive);
    }
}
