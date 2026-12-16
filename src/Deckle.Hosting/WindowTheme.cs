using Deckle.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace Deckle.Hosting;

public static class WindowTheme
{
    public static ElementTheme Current { get; private set; } = ElementTheme.Default;
    public static TitleBarTheme TitleBar { get; private set; } = TitleBarTheme.UseDefaultAppMode;

    public static ElementTheme FromName(string? themeName) => themeName switch
    {
        "Light" => ElementTheme.Light,
        "Dark"  => ElementTheme.Dark,
        _       => ElementTheme.Default,
    };

    public static void Set(ElementTheme theme)
    {
        Current = theme;
        TitleBar = theme switch
        {
            ElementTheme.Light => TitleBarTheme.Light,
            ElementTheme.Dark  => TitleBarTheme.Dark,
            _                  => TitleBarTheme.UseDefaultAppMode,
        };
    }

    public static void Apply(Window? window, string source = "app-init")
    {
        if (window is null) return;
        ThemeRequestSourceProbe.Push(source);
        if (window.Content is FrameworkElement fe)
            fe.RequestedTheme = Current;
        if (window.AppWindow?.TitleBar is { } tb)
            tb.PreferredTheme = TitleBar;
    }
}
