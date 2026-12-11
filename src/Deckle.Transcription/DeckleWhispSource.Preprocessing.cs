using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    [Event(EvtTranscriptionPreprocessed,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "input_dbfs={0,6:F1} | output_dbfs={1,6:F1} | makeup_db={2,5:+0.0;-0.0} | output_peak={3:F3}")]
    public void TranscriptionPreprocessed(double input_dbfs, double output_dbfs, double makeup_db, double output_peak)
    {
        if (IsTakeDetailEnabled((EventKeywords)Keywords.Pipeline))
            WriteEvent(EvtTranscriptionPreprocessed, input_dbfs, output_dbfs, makeup_db, output_peak);
    }
}
