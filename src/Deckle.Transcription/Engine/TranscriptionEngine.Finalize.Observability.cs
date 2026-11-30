using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics.Telemetry;

namespace Deckle.Transcription;

// Closed `reason` vocabulary of CorpusRecordSkipped.
internal static class CorpusSkipReasons
{
    public const string CorpusDisabled = "corpus_disabled";
    public const string FileRun = "file_run";
    public const string NoProfile = "no_profile";
}

// Closed `path` vocabulary of StopWait: what the person waited on after Stop.
//   None: nothing; the take was delivered as transcribed (no rewrite at the
//     length reached, or none configured).
//   Whole: the whole raw text was rewritten at Stop, one request.
//   LastBlock: the take was rewritten while spoken; only the block left open
//     at Stop, or requests still out, were waited for.
//   StepChange: a step took over and sent blocks again; the wait includes
//     rewriting the beginning of the take once more.
internal static class StopWaitPaths
{
    public const string None = "none";
    public const string Whole = "whole";
    public const string LastBlock = "last_block";
    public const string StepChange = "step_change";
}

public sealed partial class TranscriptionEngine
{
    // The three moments of a dictation's wait after Stop, in ms from the Stop
    // press (0 when there was none), and the length rewriting starts at.
    private readonly record struct StopWaitTimings(
        long StopToTextMs, long RewriteWaitMs, long StopToDeliveredMs, int StartChars);

    private void RecordPipelineMetrics(
        PipelineProduction production,
        string rawText,
        FinalizeRewrite rewrite,
        FinalizeDelivery delivery,
        long clipboardMs,
        bool isFileRun,
        double recordingDurationSec,
        StopWaitTimings stopWait = default)
    {
        int finalWordCount = TextMetrics.CountWords(rewrite.Text);
        long hotkeyToCaptureMs = _hotkeySw?.ElapsedMilliseconds ?? 0;
        long recordDrainMs = (long)_recordDrainDuration.TotalMilliseconds;
        long stopToPipelineMs = _stopToPipelineSw?.ElapsedMilliseconds ?? 0;
        long engineInitMs = production.InitMs;
        long decodeMs = Math.Max(0, production.TotalTranscribeMs - engineInitMs);
        string strategyLabel = _backend.Name;

        if (isFileRun)
        {
            if (delivery.Outcome == TranscriptionOutcome.SavedToFile)
                DeckleWhispSource.Log.FileTranscriptionCompleted();
        }
        else
        {
            DeckleWhispSource.Log.DictationCopied();
        }

        DeckleWhispSource.Log.PipelineCompletedDetail(delivery.Outcome.ToString());
        DeckleWhispSource.Log.PipelineTimings(
            recordingDurationSec, _modelLoadMs, hotkeyToCaptureMs, recordDrainMs,
            stopToPipelineMs, engineInitMs, decodeMs, rewrite.LlmMs,
            clipboardMs);
        DeckleWhispSource.Log.PipelineLlmMetrics(
            rewrite.LlmLoadMs,
            rewrite.LlmPromptEvalMs,
            rewrite.LlmEvalMs,
            rewrite.LlmPromptTokens,
            rewrite.LlmEvalTokens);
        DeckleWhispSource.Log.PipelineOutputs(
            production.NSegments,
            rewrite.Text.Length,
            finalWordCount,
            strategyLabel,
            rewrite.Profile?.Name ?? "(none)",
            delivery.Outcome.ToString());
        if (!isFileRun)
        {
            DeckleWhispSource.Log.StopWait(
                stopWait.StopToTextMs,
                stopWait.StopToDeliveredMs,
                stopWait.RewriteWaitMs,
                rewrite.WaitPath,
                rewrite.Waited,
                rewrite.Queued,
                rewrite.Resent,
                rewrite.WaitLoadMs,
                rewrite.TailChars,
                stopWait.StartChars);
        }

        _recordingSw?.Stop();

        RecordCorpus(production, rawText, rewrite, isFileRun, recordingDurationSec, decodeMs);
    }

    private void RecordCorpus(
        PipelineProduction production,
        string rawText,
        FinalizeRewrite rewrite,
        bool isFileRun,
        double recordingDurationSec,
        long decodeMs)
    {
        var telemetrySettings = _host.Telemetry;
        if (!telemetrySettings.CorpusEnabled)
        {
            DeckleWhispSource.Log.CorpusRecordSkipped(CorpusSkipReasons.CorpusDisabled);
            return;
        }
        if (isFileRun)
        {
            DeckleWhispSource.Log.CorpusRecordSkipped(CorpusSkipReasons.FileRun);
            return;
        }

        var asrSettings = _host.Transcription.Engine;
        int rawWordCount = TextMetrics.CountWords(rawText);
        string asrTier = CorpusTier.Resolve(rawWordCount);

        ReadOnlyMemory<float> corpusAudioMemory =
            telemetrySettings.AudioCorpusContent == AudioCorpusContent.AlwaysRaw
                ? production.RawAudio
                : production.BackendAudio;
        string corpusContent = !corpusAudioMemory.Equals(production.RawAudio) ? "processed" : "raw";
        float[] corpusAudio = MemoryMarshal.TryGetArray(corpusAudioMemory, out ArraySegment<float> segment)
            && segment.Offset == 0
            && segment.Count == segment.Array!.Length
                ? segment.Array
                : corpusAudioMemory.ToArray();
        string audioFileName = telemetrySettings.RecordAudioCorpus
            ? (WavCorpusWriter.Write(_transcriptionId, corpusAudio) ?? "")
            : "";

        DeckleWhispSource.Log.CorpusAsrRecorded(
            transcription_id:      _transcriptionId,
            audio_file:            audioFileName,
            bucket:                "raw",
            tier:                  asrTier,
            backend:               _backend.Name,
            model:                 DescribeAsrModel(asrSettings),
            language:              "",
            prompt_or_instruction: "",
            text:                  rawText,
            text_words:            rawWordCount,
            text_chars:            rawText.Length,
            duration_seconds:      recordingDurationSec,
            words_per_second:      recordingDurationSec > 0 ? rawWordCount / recordingDurationSec : 0,
            elapsed_ms:            decodeMs,
            audio_content:         corpusContent);

        if (rewrite.Profile is null)
        {
            DeckleWhispSource.Log.CorpusRecordSkipped(CorpusSkipReasons.NoProfile);
            return;
        }

        int rewriteWordCount = TextMetrics.CountWords(rewrite.Text);
        string rewriteBucket = CorpusPaths.Sanitize(
            $"rewrite-{CorpusPaths.Slugify(rewrite.Profile.Name)}-{rewrite.Profile.Id}");
        DeckleWhispSource.Log.CorpusRewriteRecorded(
            transcription_id:      _transcriptionId,
            audio_file:            audioFileName,
            bucket:                rewriteBucket,
            rewrite_profile_id:    rewrite.Profile.Id,
            rewrite_profile_name:  rewrite.Profile.Name,
            // The event fields keep their Ollama-era names (ETW manifest); the
            // values are the profile's provider endpoint and model.
            ollama_endpoint:       _host.Llm.Providers.Find(p => p.Id == rewrite.Profile.ProviderId)?.Endpoint ?? "",
            ollama_model:          rewrite.Profile.Model ?? "",
            prompt_template_hash:  PromptTemplateHash.Of(rewrite.Profile),
            text:                  rewrite.Text,
            text_words:            rewriteWordCount,
            text_chars:            rewrite.Text.Length,
            elapsed_ms:            rewrite.LlmMs);
    }

    // The model of the corpus line: the model folder's name and the encoder's
    // precision ("parakeet-tdt-0.6b-v3-ultra/fp32"). The corpus line keeps its
    // language and prompt fields, empty: the engine has neither to record.
    private static string DescribeAsrModel(EngineSettings engine)
    {
        string folder = string.IsNullOrWhiteSpace(engine.ParakeetModelDirectory)
            ? EngineSettings.DefaultParakeetFolderName
            : Path.GetFileName(engine.ParakeetModelDirectory.TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return $"{folder}/{engine.ParakeetEncoder.ToString().ToLowerInvariant()}";
    }
}
