using System.Text.Json;

namespace Deckle.Browser;

public sealed class BrowserSettings
{
    private bool _keepHistory = true;
    private bool _strictTracking = true;
    private bool _smoothScrolling;

    public event EventHandler? Changed;

    public bool KeepHistory
    {
        get => _keepHistory;
        set => Set(ref _keepHistory, value);
    }

    public bool StrictTracking
    {
        get => _strictTracking;
        set => Set(ref _strictTracking, value);
    }

    public bool SmoothScrolling
    {
        get => _smoothScrolling;
        set => Set(ref _smoothScrolling, value);
    }

    public bool Differs => !_keepHistory || !_strictTracking || _smoothScrolling;

    public void Reset()
    {
        bool changed = Differs;
        _keepHistory = true;
        _strictTracking = true;
        _smoothScrolling = false;
        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Set(ref bool field, bool value)
    {
        if (field == value) return;
        field = value;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

public static class BrowserSettingsStore
{
    private sealed record Document(bool? KeepHistory = null, bool? StrictTracking = null, bool? SmoothScrolling = null);

    public static void Save(BrowserSettings settings, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new Document(settings.KeepHistory, settings.StrictTracking, settings.SmoothScrolling)));
        File.Move(temp, path, overwrite: true);
    }

    public static BrowserSettings Load(string path)
    {
        var settings = new BrowserSettings();
        try
        {
            if (!File.Exists(path)) return settings;
            Document? document = JsonSerializer.Deserialize<Document>(File.ReadAllText(path));
            if (document?.KeepHistory is { } keep) settings.KeepHistory = keep;
            if (document?.StrictTracking is { } strict) settings.StrictTracking = strict;
            if (document?.SmoothScrolling is { } smooth) settings.SmoothScrolling = smooth;
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                                       or NotSupportedException or ArgumentException)
        {
            return new BrowserSettings();
        }
    }
}
