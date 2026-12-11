using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

[EventSource(Name = "Deckle-SettingsUx")]
public sealed class DeckleSettingsUxSource : DeckleEventSource
{
    public static readonly DeckleSettingsUxSource Log = new();

    private DeckleSettingsUxSource() { }

    // Event ids are public in the ETW manifest; never reuse an id after deleting an event
    public const int EvtSettingChanged         = 1;
    public const int EvtSectionReset           = 2;
    public const int EvtSectionResetDetail     = 3;
    public const int EvtFolderActionFailed     = 6;
    public const int EvtSettingWritten         = 7;

    [Event(EvtSettingChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "setting={0} | value={1}")]
    public void SettingChanged(string setting, string value)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtSettingChanged, setting, SettingValueRedaction.Redact(setting, value));
    }

    [Event(EvtSettingWritten,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Tags = ObservationTags.Milestone,
           Message = "A setting was changed")]
    public void SettingWritten(string module, string setting, string old_value, string new_value)
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtSettingWritten, module, setting, old_value, new_value);
    }

    [Event(EvtSectionReset,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A settings section was reset to defaults")]
    public void SectionReset()
    {
        if (IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtSectionReset);
    }

    [Event(EvtSectionResetDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "section={0}")]
    public void SectionResetDetail(string section)
    {
        if (IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtSectionResetDetail, section);
    }

    [Event(EvtFolderActionFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "A folder action from Settings failed and did not happen\naction={0} | ex_type={1} | hr=0x{2:X8} | ex_message={3}")]
    public void FolderActionFailed(string action, string ex_type, int hr, string ex_message)
    {
        if (IsEnabled(EventLevel.Error, (EventKeywords)Keywords.Lifecycle))
            WriteEvent(EvtFolderActionFailed, action, ex_type, hr, ScrubUserProfile(ex_message));
    }

    internal static string ScrubUserProfile(string text) => PathRedaction.Redact(text);
}

internal static class SettingValueRedaction
{
    internal const string Redacted = "(changed)";

    private static readonly HashSet<string> s_valueBearing = new(StringComparer.Ordinal)
    {
        "Audio input device",
    };

    internal static string Redact(string setting, string value)
        => s_valueBearing.Contains(setting) ? value : Redacted;
}
