using Deckle.Hosting;
using Deckle.Shell;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace Deckle.Hud;

public enum ThemeFollowOutcome { Ok, Repaired, Failed }

public readonly record struct ThemeReading(ElementTheme Root, SystemBackdropTheme Material);

public static class ThemeFollow
{
    public static ElementTheme Expected(ElementTheme chosen, ElementTheme system)
        => chosen is ElementTheme.Light or ElementTheme.Dark ? chosen : system;

    public static bool Matches(ElementTheme expected, ThemeReading reading)
        => reading.Root == expected
           && reading.Material == (expected == ElementTheme.Dark ? SystemBackdropTheme.Dark : SystemBackdropTheme.Light);

    public static ThemeFollowOutcome Decide(ElementTheme expected, ThemeReading before, ThemeReading after)
        => Matches(expected, before) ? ThemeFollowOutcome.Ok
           : Matches(expected, after) ? ThemeFollowOutcome.Repaired
           : ThemeFollowOutcome.Failed;
}

public sealed class ThemeFollowCheck
{
    // Held for the process: a UISettings nothing references stops raising ColorValuesChanged.
    private static readonly UISettings SystemColors = new();
    // A system switch reaches XAML and the material after ColorValuesChanged, and a
    // window's material takes its theme after the window's first frames.
    private static readonly TimeSpan SettleDelay = TimeSpan.FromSeconds(1);

    private readonly Window _window;
    private readonly string _surface;
    private readonly DispatcherQueueTimer _settle;

    public ThemeFollowCheck(Window window, string surface)
    {
        _window = window;
        _surface = surface;
        _settle = window.DispatcherQueue.CreateTimer();
        _settle.Interval = SettleDelay;
        _settle.IsRepeating = false;
        _settle.Tick += (timer, _) =>
        {
            timer.Stop();
            Run();
        };
        SystemColors.ColorValuesChanged += (_, _) => window.DispatcherQueue.TryEnqueueObserved(
            "ui-update", surface, Schedule, "HUD", "system theme check");
    }

    public void Schedule()
    {
        _settle.Stop();
        _settle.Start();
    }

    public ThemeFollowOutcome Run()
    {
        if (_window.Content is not FrameworkElement root || _window.SystemBackdrop is not ActiveMicaBackdrop backdrop)
            return ThemeFollowOutcome.Ok;
        ElementTheme expected = ThemeFollow.Expected(WindowTheme.Current, SystemTheme());
        var before = new ThemeReading(root.ActualTheme, backdrop.Theme);
        if (ThemeFollow.Matches(expected, before)) return ThemeFollowOutcome.Ok;

        WindowTheme.Apply(_window, "system");
        backdrop.Refresh();
        var after = new ThemeReading(root.ActualTheme, backdrop.Theme);
        ThemeFollowOutcome outcome = ThemeFollow.Decide(expected, before, after);
        if (outcome == ThemeFollowOutcome.Repaired)
            DeckleHudSource.Log.ThemeMissRepaired(_surface, expected.ToString(), before.Root.ToString(), before.Material.ToString());
        else
            DeckleHudSource.Log.ThemeMissPersisted(_surface, expected.ToString(), before.Root.ToString(), before.Material.ToString());
        return outcome;
    }

    private static ElementTheme SystemTheme()
    {
        Windows.UI.Color text = SystemColors.GetColorValue(UIColorType.Foreground);
        return text.R == 255 && text.G == 255 && text.B == 255 ? ElementTheme.Dark : ElementTheme.Light;
    }
}
