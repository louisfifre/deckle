namespace Deckle.Llm.Rewrite;

// One closed run of utterances that leaves for rewriting on its own, while the
// dictation keeps recording. Index is 0-based and follows the speech order, so
// the assembled text is the batches in Index order.
//
// StartsParagraph tells the assembly how to join this batch to the one before
// it: a paragraph break when the speaker paused long enough at the seam, a
// space otherwise (DictationBatcher).
public sealed record DictationBatch(int Index, string Text, bool StartsParagraph);
