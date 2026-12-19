using CommunityToolkit.WinUI.Controls;
using Deckle.App.SelfCheck;
using Deckle.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Diagnostics.Logging;
using Deckle.Diagnostics.Telemetry;
using Deckle.Vision;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.App;

public partial class App
{
    private static void SeedDiagnosticsSample()
    {
        LoggingSettings logging = LoggingSettingsService.Instance.Current;
        logging.DetailedLogs = true;
        logging.ApplicationLogToDisk = true;
        LoggingSettingsService.Instance.Save();

        TelemetrySettings telemetry = TelemetrySettingsService.Instance.Current;
        telemetry.CorpusEnabled = true;
        telemetry.RecordAudioCorpus = true;
        TelemetrySettingsService.Instance.Save();
    }

    private static async Task CaptureDiagnosticsOpenAsync(
        SelfCheckReport report, Settings.SettingsWindow settings, string outputFolder, string captures)
    {
        SeedDiagnosticsSample();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool loaded = await settings.ShowPageAsync(typeof(Diagnostics.Logging.Views.DiagnosticsPage));
        long elapsed = clock.ElapsedMilliseconds;
        var diagnostics = settings.CurrentPage as Diagnostics.Logging.Views.DiagnosticsPage;
        diagnostics?.ViewModel.Load();

        await CaptureOpenPageAsync(report, settings, outputFolder, captures, loaded, elapsed,
            "diagnostics-open", "Diagnostics (every fold open)");
    }

    private static async Task CaptureOpenPageAsync(
        SelfCheckReport report, Settings.SettingsWindow settings, string outputFolder, string captures,
        bool loaded, long elapsedMs, string slug, string title, Func<FrameworkElement, Task>? act = null)
    {
        SelfCheckSurface surface = new("settings", slug, title, loaded,
            elapsedMs, null, 0, 0, "page-render");
        if (loaded && settings.CurrentPage is { } page)
        {
            try
            {
                foreach (SettingsExpander expander in Descendants<SettingsExpander>(page))
                    expander.IsExpanded = true;
                await Task.Delay(600);
                if (act is not null)
                {
                    await act(page);
                    await Task.Delay(300);
                }
                ElementImage.Result image = await ElementImage.CapturePageAsync(
                    page, Path.Combine(captures, $"settings-{slug}"));
                string[] files = [.. image.Files.Select(f => Path.GetRelativePath(outputFolder, f))];
                surface = surface with
                {
                    Png = files[0],
                    Parts = files.Length > 1 ? files : null,
                    Width = image.Width,
                    Height = image.Height,
                };
            }
            catch (Exception ex)
            {
                surface = surface with { Error = $"{ExceptionTypeName.Of(ex)}: {ex.Message}" };
            }
        }
        report.Surfaces.Add(surface);
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (T nested in Descendants<T>(child)) yield return nested;
        }
    }
}
