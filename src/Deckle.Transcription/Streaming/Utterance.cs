namespace Deckle.Transcription;

// One unit emitted by the SpeechSegmenter: a speech span bounded by a silence
// of the cut length or by the end of capture, handed to the ASR backend as ONE
// transcription call. Distinct from the backend's output "segment"
// (TranscriptionSegment).
//
//   Samples  — mono 16 kHz float[-1, 1], from one window before the first voice
//              to the cut margin after the last voice; the rest of the silence
//              is dropped.
//   Index    — 0-based emission order within one recording.
//   StartSec — onset of the kept span relative to the start of capture.
//   EndSec   — end of the kept span (StartSec + kept duration).
//   StartsParagraph — true when the pause from the previous utterance's last
//              voice to this one's first voice reached the paragraph length:
//              the assembled text puts a paragraph break before it.
public sealed record Utterance(
    float[] Samples,
    int Index,
    double StartSec,
    double EndSec,
    bool StartsParagraph);
