using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace Deckle.Browser.App;

internal sealed class WalkMeasures
{
    public const string HistoryFileName = "measures-history.jsonl";

    public double? LaunchToWindowReadyMs { get; set; }

    public double? LocalPageMs { get; set; }

    public double? WebViewMb { get; set; }
    public int? WebViewProcesses { get; set; }

    public double? Pinned8LoadedMb { get; set; }
    public double? Pinned8SuspendedMb { get; set; }

    public double? WakeMs { get; set; }

    public double? EngineBuildMs { get; set; }
    public int? EngineRules { get; set; }
    public string? EngineSource { get; set; }

    public Dictionary<string, double> GestureMs { get; } = [];
    public List<string> GestureFailures { get; } = [];

    public long? UiStalls { get; set; }
    public long? WorstStallMs { get; set; }

    public string Outcome { get; set; } = "failed";

    public string ToJsonLine(DateTimeOffset at, string commit, string build)
    {
        var line = new Dictionary<string, object?>
        {
            ["utc"] = at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            ["commit"] = commit,
            ["build"] = build,
            ["outcome"] = Outcome,
            ["launchToWindowReadyMs"] = Round(LaunchToWindowReadyMs),
            ["localPageMs"] = Round(LocalPageMs),
            ["webViewMb"] = Round(WebViewMb),
            ["webViewProcesses"] = WebViewProcesses,
            ["pinned8LoadedMb"] = Round(Pinned8LoadedMb),
            ["pinned8SuspendedMb"] = Round(Pinned8SuspendedMb),
            ["wakeMs"] = Round(WakeMs),
            ["engineBuildMs"] = Round(EngineBuildMs),
            ["engineRules"] = EngineRules,
            ["engineSource"] = EngineSource,
            ["gestureMs"] = GestureMs.ToDictionary(g => g.Key, g => (double?)Math.Round(g.Value, 1)),
            ["gestureFailures"] = GestureFailures,
            ["uiStalls"] = UiStalls,
            ["worstStallMs"] = WorstStallMs,
        };
        return JsonSerializer.Serialize(line);
    }

    private static double? Round(double? value) => value is { } v ? Math.Round(v, 1) : null;

    public string AppendToHistory(string outputFolder, DateTimeOffset at)
    {
        string folder = HistoryFolder() ?? outputFolder;
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, HistoryFileName);
        File.AppendAllText(path, ToJsonLine(at, Commit(), BuildName) + Environment.NewLine);
        return path;
    }

    private static string BuildName =>
#if DEBUG
        "Debug";
#else
        "Release";
#endif

    private static string? HistoryFolder()
    {
        for (DirectoryInfo? at = new(AppContext.BaseDirectory); at is not null; at = at.Parent)
        {
            if (string.Equals(at.Name, "artifacts", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(at.FullName, "self-check", "browser");
        }
        return null;
    }

    private static string Commit()
    {
        try
        {
            string? repo = HistoryFolder() is { } folder ? Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(folder))) : null;
            if (repo is null) return "unknown";
            var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add("-C");
            start.ArgumentList.Add(repo);
            start.ArgumentList.Add("rev-parse");
            start.ArgumentList.Add("--short=8");
            start.ArgumentList.Add("HEAD");
            using Process? process = Process.Start(start);
            if (process is null) return "unknown";
            string head = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit(5000);
            return head.Length > 0 ? head : "unknown";
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return "unknown";
        }
    }
}
