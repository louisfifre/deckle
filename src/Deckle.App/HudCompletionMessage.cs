using Deckle.Transcription;

namespace Deckle.App;

internal enum HudCompletionMessage { Hidden, Copied, FileSaved }

internal static class HudCompletion
{
    public static HudCompletionMessage For(TranscriptionOutcome outcome) => outcome switch
    {
        TranscriptionOutcome.ClipboardOnly => HudCompletionMessage.Copied,
        TranscriptionOutcome.SavedToFile => HudCompletionMessage.FileSaved,
        _ => HudCompletionMessage.Hidden,
    };
}
