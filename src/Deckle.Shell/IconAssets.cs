using Microsoft.UI.Windowing;

namespace Deckle.Shell;

public enum MarkState { Rest, Recording, Rewriting }

public static class IconAssets
{
    private static string TrayIconFile(MarkState state, bool incident)
        => $"deckle--state--{Name(state)}{(incident ? "--incident--true" : "")}.ico";

    internal static string WindowIconFile(bool recording)
        => TrayIconFile(recording ? MarkState.Recording : MarkState.Rest, incident: false);

    private static string ImageFile(MarkState state)
        => $"deckle--state--{Name(state)}--32px.png";

    private static string Name(MarkState state) => state switch
    {
        MarkState.Recording => "recording",
        MarkState.Rewriting => "rewriting",
        _                   => "rest",
    };

    public static string? ResolvePath(bool recording)
        => Resolve(WindowIconFile(recording));

    public static string? ResolveTrayIconPath(MarkState state, bool incident)
        => Resolve(TrayIconFile(state, incident));

    public static string? ResolveImagePath(bool recording)
        => Resolve(ImageFile(recording ? MarkState.Recording : MarkState.Rest));

    public static void ApplyToWindow(AppWindow appWindow, bool recording = false)
    {
        var path = ResolvePath(recording);
        if (path is not null) appWindow.SetIcon(path);
    }

    private static string? Resolve(string fileName)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Icons", fileName);
        return File.Exists(path) ? Path.GetFullPath(path) : null;
    }
}
