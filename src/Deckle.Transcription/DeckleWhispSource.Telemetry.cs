using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public sealed partial class DeckleWhispSource
{
    [Event(EvtCorpusAsrRecorded,
           Level = EventLevel.Verbose,
           Tags = ObservationTags.Dataset,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Message = "bucket={2} | tier={3} | text_words={9} | words_per_second={12:F1} | audio_content={14}")]
    public void CorpusAsrRecorded(
        string transcription_id,
        string audio_file,
        string bucket,
        string tier,
        string backend,
        string model,
        string language,
        string prompt_or_instruction,
        string text,
        int    text_words,
        int    text_chars,
        double duration_seconds,
        double words_per_second,
        long   elapsed_ms,
        string audio_content)
    {
        if (!base.IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Heartbeat)) return;
        WriteEvent(EvtCorpusAsrRecorded,
            transcription_id, audio_file, bucket, tier,
            backend, model, language, prompt_or_instruction,
            text, text_words, text_chars, duration_seconds,
            words_per_second, elapsed_ms, audio_content);
    }

    [Event(EvtCorpusRewriteRecorded,
           Level = EventLevel.Verbose,
           Tags = ObservationTags.Dataset,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Message = "bucket={2} | rewrite_profile_name={4} | text_words={9} | elapsed_ms={11}")]
    public void CorpusRewriteRecorded(
        string transcription_id,
        string audio_file,
        string bucket,
        string rewrite_profile_id,
        string rewrite_profile_name,
        string ollama_endpoint,
        string ollama_model,
        string prompt_template_hash,
        string text,
        int    text_words,
        int    text_chars,
        long   elapsed_ms)
    {
        if (!base.IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Heartbeat)) return;
        WriteEvent(EvtCorpusRewriteRecorded,
            transcription_id, audio_file, bucket,
            rewrite_profile_id, rewrite_profile_name,
            ollama_endpoint, ollama_model, prompt_template_hash,
            text, text_words, text_chars, elapsed_ms);
    }

    [Event(EvtCorpusRecordSkipped,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Heartbeat,
           Message = "reason={0}")]
    public void CorpusRecordSkipped(string reason)
    {
        if (!base.IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Heartbeat)) return;
        WriteEvent(EvtCorpusRecordSkipped, reason);
    }
}
