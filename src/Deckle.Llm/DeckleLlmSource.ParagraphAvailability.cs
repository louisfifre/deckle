using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Llm;

public sealed partial class DeckleLlmSource
{
    [Event(EvtParagraphRewriteAvailabilityChanged,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "Paragraph rewriting availability changed")]
    public void ParagraphRewriteAvailabilityChanged(string state, string previous)
    {
        if (IsEnabled()) WriteEvent(EvtParagraphRewriteAvailabilityChanged, state, previous);
    }
}
