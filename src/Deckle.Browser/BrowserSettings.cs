using System.Text.Json;

namespace Deckle.Browser;

// The browser's own settings, kept to the few a person may need to move: whether
// history is kept and whether tracking protection is at its strict level. Plain
// state, no window; the defaults are what a person who never opens Settings
// has. Saved as JSON by BrowserSettingsStore; a private window keeps its own
// in memory and writes nothing.
public sealed class BrowserSettings
{
    private bool _keepHistory = true;
    private bool _strictTracking = true;
    private bool _smoothScrolling;

    /// <summary>Raised after a value changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Whether visits are recorded. Off, no new visit is kept and the
    /// address field's suggestions stop growing.</summary>
    public bool KeepHistory
    {
        get => _keepHistory;
        set => Set(ref _keepHistory, value);
    }

    /// <summary>Tracking protection on is the engine's Strict level, off is
    /// its standard (Balanced) one.</summary>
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

    /// <summary>True while a value differs from its default.</summary>
    public bool Differs => !_keepHistory || !_strictTracking || _smoothScrolling;

    /// <summary>Every value back to its default.</summary>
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

// Saves and loads BrowserSettings as JSON in a given file, as SessionStore does.
// A missing, damaged or unreadable file is the defaults, and a value absent
// from a file saved before it existed keeps its default.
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
