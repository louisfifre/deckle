using Deckle.Diagnostics;
using Deckle.Settings;
using Deckle.Vision;
using WinRT.Interop;

namespace Deckle.App;

public partial class App
{
    private InterfaceCaptureGate? _interfaceCaptureGate;

    private InterfaceCaptureGate InterfaceCapture => _interfaceCaptureGate ??= new InterfaceCaptureGate(
        () => DeveloperModeEnabled,
        RunInterfaceCaptureAsync,
        () => ShowSettingsWindowLazy(),
        folder => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = folder,
            UseShellExecute = true,
        }));

    private async Task<InterfaceCaptureOutcome> RunInterfaceCaptureAsync()
    {
        InterfaceCaptureRun? run = null;
        try
        {
            run = InterfaceCaptureRun.Begin(DateTimeOffset.Now);
        }
        catch (Exception)
        {
            return new InterfaceCaptureOutcome(InterfaceCaptureRun.CapturesDirectory, 0, 1);
        }

        string step = "capture_windows";
        try
        {
            nint settingsHwnd = _settingsWindow is null ? 0 : WindowNative.GetWindowHandle(_settingsWindow);
            Dictionary<nint, string> known = NamedWindows();

            foreach (nint hwnd in InterfaceCaptureRun.VisibleWindows())
            {
                if (hwnd == settingsHwnd) continue;
                string name = known.TryGetValue(hwnd, out string? n) ? n : InterfaceCaptureRun.TitleOf(hwnd);
                await run.CaptureAsync(hwnd, name);
            }

            if (_settingsWindow is { } settings && settingsHwnd != 0)
            {
                step = "walk_settings_pages";
                await settings.CaptureEachPageAsync((pageTag, label) =>
                    run.CaptureAsync(settingsHwnd, "settings", InterfaceCaptureNames.PageSlug(pageTag), label));
            }

            run.Complete();
        }
        catch (Exception ex)
        {
            run.Stop(step, ex);
        }

        return new InterfaceCaptureOutcome(run.Directory, run.Captured, run.Failed);
    }

    private async void CaptureInterfaceFromTray()
    {
        try
        {
            await InterfaceCapture.FromTrayAsync();
        }
        catch (Exception ex)
        {
            DeckleAppSource.Log.CaptureFolderOpenFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private Dictionary<nint, string> NamedWindows()
    {
        var names = new Dictionary<nint, string>();
        void Add(Microsoft.UI.Xaml.Window? window, string name)
        {
            if (window is not null) names[WindowNative.GetWindowHandle(window)] = name;
        }
        Add(_logWindow, "log");
        Add(_hudWindow, "hud");
        return names;
    }
}
