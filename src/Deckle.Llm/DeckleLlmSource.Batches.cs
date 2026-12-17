using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Llm;

public sealed partial class DeckleLlmSource
{
    [Event(EvtBatchRewriteSentDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "batch_index={0} | chars={1} | profile={2}")]
    public void BatchRewriteSentDetail(int batch_index, int chars, string profile)
    {
        if (IsEnabled()) WriteEvent(EvtBatchRewriteSentDetail, new object[] { batch_index, chars, profile });
    }

    [Event(EvtBatchRewriteReturnedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "batch_index={0} | elapsed_ms={1} | in_chars={2} | out_chars={3}")]
    public void BatchRewriteReturnedDetail(int batch_index, long elapsed_ms, int in_chars, int out_chars)
    {
        if (IsEnabled()) WriteEvent(EvtBatchRewriteReturnedDetail, new object[] { batch_index, elapsed_ms, in_chars, out_chars });
    }

    [Event(EvtBatchRewriteProfileChanged,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "The dictation reached a step: what was said is rewritten in that step's blocks")]
    public void BatchRewriteProfileChanged()
    {
        if (IsEnabled()) WriteEvent(EvtBatchRewriteProfileChanged);
    }

    [Event(EvtBatchRewriteProfileChangedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "generation={0} | profile={1} | passages={2} | block_chars={3}")]
    public void BatchRewriteProfileChangedDetail(int generation, string profile, int passages, int block_chars)
    {
        if (IsEnabled()) WriteEvent(EvtBatchRewriteProfileChangedDetail, new object[] { generation, profile, passages, block_chars });
    }

    [Event(EvtBatchRewriteReadingIgnored,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "batch_index={0} | generation={1}")]
    public void BatchRewriteReadingIgnored(int batch_index, int generation)
    {
        if (IsEnabled()) WriteEvent(EvtBatchRewriteReadingIgnored, batch_index, generation);
    }

    [Event(EvtBatchRewriteFellBack,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Pipeline,
           Message = "A dictation batch could not be rewritten and keeps its raw text\nreason={1} | batch_index={0} | ex_type={2} | ex_message={3}")]
    public void BatchRewriteFellBack(int batch_index, string reason, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtBatchRewriteFellBack, new object[] { batch_index, reason, ex_type, ex_message });
    }
}
