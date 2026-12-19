using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    [Event(EvtSegmentRecognized,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "index={0,3} | start_s={1,6:F1} | end_s={2,6:F1} | duration_s={3,5:F1} | no_speech_probability={4:F3} | average_probability={5:F3} | minimum_probability={6:F3} | text_tokens={7,4} | tokens={8,4} | characters={9,5}")]
    public void SegmentRecognized(
        int index,
        double start_s,
        double end_s,
        double duration_s,
        double no_speech_probability,
        double average_probability,
        double minimum_probability,
        int text_tokens,
        int tokens,
        int characters)
    {
        if (!OperationalLogAdmission.IsDetailEnabled(
                OperationalLogActivity.Transcription,
                this,
                EventLevel.Verbose,
                (EventKeywords)Keywords.Pipeline)) return;
        WriteEvent(
            EvtSegmentRecognized,
            index,
            start_s,
            end_s,
            duration_s,
            no_speech_probability,
            average_probability,
             minimum_probability,
             text_tokens,
             tokens,
             characters);
    }
}
