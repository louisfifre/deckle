namespace Deckle.Shell.Taskbar;

internal static class NativeLogRelay
{
    public static void Relay(NativeLogRecord record)
    {
        DeckleShellTaskbarSource log = DeckleShellTaskbarSource.Log;
        string fields = record.FieldsText();

        switch (record.Level)
        {
            case NativeLogLevel.Verbose:
                break;
            case NativeLogLevel.Warning:
                log.NativeEngineWarning(record.Event, record.Message, fields);
                break;
            case NativeLogLevel.Error:
                log.NativeEngineError(record.Event, record.Message, fields);
                break;
            default:
                log.NativeEngineNote(record.Event, fields);
                break;
        }
    }
}
