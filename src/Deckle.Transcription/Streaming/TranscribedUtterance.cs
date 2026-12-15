namespace Deckle.Transcription;

// The text of one utterance as the streaming consumer appends it to the take.
//   Index           — the source Utterance's 0-based emission order.
//   Text            — the trimmed, non-empty transcript of that utterance.
//   StartsParagraph — the assembled text puts a paragraph break ("\n\n")
//                     before it, a single space otherwise. Resolved by the
//                     consumer: a paragraph whose utterance was dropped
//                     carries over to this one, and the take's first text
//                     never starts one.
public sealed record TranscribedUtterance(int Index, string Text, bool StartsParagraph);
