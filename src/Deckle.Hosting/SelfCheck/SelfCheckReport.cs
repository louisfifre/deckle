using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deckle.Hosting.SelfCheck;

public sealed class SelfCheckReport
{
    public const string FileName = "report.json";

    private const string MicrophoneOpenFailedEvent = "MicrophoneOpenFailed";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [JsonIgnore]
    public IReadOnlyList<string> RequiredWindows { get; set; } = [];

    [JsonIgnore]
    public bool RequiresMicrophone { get; set; }

    public string Version { get; set; } = "";
    public string Build { get; set; } = "";
    public string DataRoot { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }

    public bool Completed { get; set; }
    public string? Current { get; set; }

    public string? Fatal { get; set; }

    public List<SelfCheckSurface> Surfaces { get; set; } = [];
    public SelfCheckMicrophone? Microphone { get; set; }

    public SelfCheckPerf? Perf { get; set; }
    public List<SelfCheckLogEvent> Errors { get; set; } = [];

    public List<string> Composed { get; set; } = [];
    public List<SelfCheckLeftOut> LeftOut { get; set; } = [];

    public List<string> Failures { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public string Outcome { get; set; } = "failed";

    public string? Only { get; set; }

    public List<string>? Views { get; set; }

    public void Judge()
    {
        var failures = new List<string>();
        var warnings = new List<string>();

        if (Fatal is not null)
            failures.Add($"The run stopped on an exception: {Fatal}");
        if (!Completed)
            failures.Add($"The run did not reach its end; it was in: {Current ?? "(before the first step)"}.");

        foreach (SelfCheckSurface surface in Surfaces)
        {
            if (!surface.Loaded && surface.Error is not null)
                failures.Add($"{surface.Name}: failed after {surface.Ms} ms: {surface.Error}");
            else if (!surface.Loaded)
                failures.Add($"{surface.Name}: did not load (navigation did not complete in {surface.Ms} ms).");
            else if (surface.Png is null)
                failures.Add($"{surface.Name}: loaded but its image could not be taken ({surface.Error ?? "no pixels"}).");
            else if (surface.PopupsStillOpen > 0)
                failures.Add($"{surface.Name}: its image was taken with {surface.PopupsStillOpen} popup(s) open over the page.");
        }

        if (Only is null)
        {
            foreach (string window in RequiredWindows)
            {
                if (!Surfaces.Any(s => s.Window == window))
                    failures.Add($"{window}: never walked, so nothing was checked there.");
            }
        }
        else if (Completed && !Surfaces.Any(s => s.Name == Only || (s.Window == Only && !Only.Contains('/'))))
        {
            failures.Add(Views is { Count: > 0 }
                ? $"{Only}: no such view, so nothing was checked. The views there are: {string.Join(", ", Views)}."
                : $"{Only}: never walked, so nothing was checked there.");
        }

        if (Microphone is null)
        {
            if (Only is null && RequiresMicrophone) failures.Add("microphone: the probe never ran.");
        }
        else
        {
            switch (Microphone.Outcome)
            {
                case SelfCheckMicrophone.Ok:
                    break;
                case SelfCheckMicrophone.DeviceMissing:
                case SelfCheckMicrophone.DeviceBusy:
                case SelfCheckMicrophone.DeviceRefused:
                    warnings.Add($"microphone: {Microphone.Outcome} ({Microphone.ErrorName}); the native library loaded.");
                    break;
                default:
                    failures.Add(
                        $"microphone: {Microphone.Outcome} at stage {Microphone.Stage ?? "?"} ({Microphone.ErrorName} {Microphone.ErrorCode}).");
                    break;
            }
        }

        if (Perf?.Dictation is { } dictation)
        {
            if (dictation.Outcome == SelfCheckDictation.Skipped)
                warnings.Add($"dictation: skipped ({dictation.Reason}).");
            else if (dictation.Outcome == SelfCheckDictation.Failed)
                failures.Add($"dictation: the engine returned no text ({dictation.Reason}).");
        }

        bool machineMicrophoneFact = Microphone?.Outcome is SelfCheckMicrophone.DeviceMissing
            or SelfCheckMicrophone.DeviceBusy or SelfCheckMicrophone.DeviceRefused;
        List<SelfCheckLogEvent> failing = Errors
            .Where(e => !(machineMicrophoneFact && e.Event == MicrophoneOpenFailedEvent))
            .ToList();
        if (failing.Count > 0)
            failures.Add($"{failing.Count} log event(s) at Error or Critical during the run: "
                + string.Join(", ", failing.Select(e => e.Event).Distinct()));

        foreach (SelfCheckSurface surface in Surfaces)
        {
            if (surface.Void is not null)
                failures.Add($"{surface.Name}: void: {surface.Void}");
        }

        Failures = failures;
        Warnings = warnings;
        Outcome = failures.Count == 0 ? "passed"
            : Surfaces.Any(s => s.Void is not null) ? "void"
            : "failed";
    }

    public string ToJson()
    {
        Judge();
        return JsonSerializer.Serialize(this, Json);
    }

    public void Save(string folder)
    {
        string path = Path.Combine(folder, FileName);
        string temp = path + ".tmp";
        File.WriteAllText(temp, ToJson());
        File.Move(temp, path, overwrite: true);
    }

    public static SelfCheckReport? Parse(string json)
    {
        try { return JsonSerializer.Deserialize<SelfCheckReport>(json, Json); }
        catch (JsonException) { return null; }
    }
}

public sealed record SelfCheckSurface(
    string Window, string? Page, string? Label, bool Loaded, long Ms, string? Png,
    int PopupsClosed = 0, int PopupsStillOpen = 0,
    string? Technique = null, int Width = 0, int Height = 0,
    string[]? Parts = null, string? Error = null, string? Void = null)
{
    [JsonIgnore]
    public string Name => Page is null ? Window : $"{Window}/{Page}";
}

public sealed record SelfCheckLeftOut(string Piece, string Why);

public sealed record SelfCheckLogEvent(string Timestamp, string Level, string Provider, string Event, string Message);

public sealed record SelfCheckMicrophone(string Outcome, string? Stage, string ErrorName, string ErrorCode)
{
    public const string Ok = "ok";
    public const string LoadFailed = "load_failed";
    public const string InitializeFailed = "initialize_failed";
    public const string DeviceMissing = "device_missing";
    public const string DeviceBusy = "device_busy";
    public const string DeviceRefused = "device_refused";
}

public static class SelfCheckLogReader
{
    private static readonly HashSet<string> Severe = new(StringComparer.Ordinal) { "Critical", "Error" };

    public static List<SelfCheckLogEvent> ReadSevere(IEnumerable<string> lines)
    {
        var found = new List<SelfCheckLogEvent>();
        foreach (string line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(line);
                JsonElement root = doc.RootElement;
                string level = Text(root, "level");
                if (!Severe.Contains(level)) continue;

                string message = Text(root, "message");
                int firstLineEnd = message.IndexOf('\n');
                if (firstLineEnd >= 0) message = message[..firstLineEnd];

                found.Add(new SelfCheckLogEvent(
                    Text(root, "timestamp"), level, Text(root, "provider"), Text(root, "event"), message));
            }
            catch (JsonException)
            {
            }
        }
        return found;
    }

    private static string Text(JsonElement root, string name)
        => root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    public static List<SelfCheckLogEvent> ReadSevereFromFile(string path)
    {
        if (!File.Exists(path)) return [];

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line) lines.Add(line);
        return ReadSevere(lines);
    }
}
