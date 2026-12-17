using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Text;
using System.Threading.Channels;
using Deckle.Audio;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Transcription;
using Deckle.Vad;
using Deckle.Localization;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    private async Task<PipelineProduction?> ProduceStreamingAsync(
        CancellationToken producerCt, CancellationToken drainCt, Task<bool> primeTask)
    {
        StreamingRewriteTake rewriteTake = StartStreamingRewrite();
        using IDisposable? rewriteFeed = FeedStreamingRewrite(rewriteTake);

        using IDisposable? recoveryFeed = FeedRecovery();

        var policy = new SegmentedTranscriptionPolicy(
            ApplyPreprocessing: true,
            RejectIncompleteResults: false,
            StopCaptureOnPrimeFailure: true,
            DeliveredText: rewriteTake.Rewriter is null ? null : rewriteTake.Snapshot);
        SegmentedTranscriptionSession<StreamingConsumeResult> session =
            StartSegmentedTranscription(policy, drainCt, primeTask);

        Stopwatch? recordSw = null;
        int hbFrames = 0;

        double hbSumSquares = 0;
        float hbMaxRms = 0f;
        int hbLevelFrames = 0;

        static double ToDbfs(double rms) => rms > 1e-6 ? 20.0 * Math.Log10(rms) : -120.0;

        void OnFrame(CaptureFrame f)
        {
            session.Push(f);
            UtteranceProgressChanged?.Invoke(session.Progress);

            bool heartbeat = ++hbFrames >= 20;
            if (heartbeat)
            {
                hbFrames = 0;
                HotLoops.WhispStreamingHeartbeat.Tick();
            }

            if (!OperationalLogAdmission.IsSummaryEnabled(
                    OperationalLogActivity.Transcription,
                    DeckleWhispSource.Log,
                    EventLevel.Verbose,
                    (EventKeywords)Keywords.Heartbeat))
            {
                return;
            }

            recordSw ??= Stopwatch.StartNew();
            hbSumSquares += (double)f.Rms * f.Rms;
            if (f.Rms > hbMaxRms) hbMaxRms = f.Rms;
            hbLevelFrames++;
            if (heartbeat)
            {
                var snap = session.Snapshot();
                double rmsDbfs = ToDbfs(Math.Sqrt(hbSumSquares / hbLevelFrames));
                double maxDbfs = ToDbfs(hbMaxRms);
                hbSumSquares = 0;
                hbMaxRms = 0f;
                hbLevelFrames = 0;
                DeckleWhispSource.Log.StreamingHeartbeat(
                    snap.State,
                    rmsDbfs,
                    maxDbfs,
                    snap.CurrentUtteranceFrames * 50,
                    snap.RequiredHangoverFrames * 50,
                    session.Backlog,
                    snap.TotalUtterancesEmitted,
                    (int)(recordSw.ElapsedMilliseconds / 1000));
            }
        }

        UtteranceProgressChanged?.Invoke(session.Progress);
        _capture.Frame += OnFrame;

        IDisposable heartbeatArmed = HotLoops.WhispStreamingHeartbeat.Arm();

        CaptureResult capture;
        try
        {
            try
            {
                capture = _capture.Record(_recordingHost, producerCt);
            }
            finally
            {
                _capture.Frame -= OnFrame;
                heartbeatArmed.Dispose();
                try { session.Complete(); }
                finally { UtteranceProgressChanged?.Invoke(default); }
            }
        }
        catch
        {
            try { await session.Completion.ConfigureAwait(false); }
            catch (Exception teardownEx)
            {
                DeckleWhispSource.Log.TeardownExceptionIgnored(
                    "streaming_capture_teardown", ExceptionTypeName.Of(teardownEx), teardownEx.Message);
            }
            throw;
        }

        _recordDrainDuration = capture.DrainDuration;

        if (capture.Outcome == CaptureOutcome.CapHit)
        {
            Interlocked.CompareExchange(
                ref _state, (int)PipelineState.Stopping, (int)PipelineState.Recording);
        }

        StreamingConsumeResult consumed;
        try
        {
            consumed = await session.Completion.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            DeckleWhispSource.Log.TranscribeSkipped("disposed");
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.StateLost);
            return null;
        }

        if (_stopToPipelineSw is { IsRunning: true }) _stopToPipelineSw.Stop();

        if (capture.Outcome == CaptureOutcome.MicError)
        {
            var (title, body) = LocalizeMicError(MicErrorKind.Unavailable, capture.ErrorCode);
            OpenMicrophoneIncident("capture", capture.ErrorCode);
            EmitUserFeedback(FB_ERROR, title, body, FB_REPLACEMENT);
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.MicrophoneError);
            return null;
        }

        if (Volatile.Read(ref _selfStopReason) is { } selfStopReason)
        {
            if (selfStopReason == TakeEndReasons.TranscriptionUnavailable)
                EmitTranscriptionUnavailable();
            FinishTake(TranscriptionOutcome.None, selfStopReason);
            return null;
        }

        if (Interlocked.CompareExchange(
                ref _state,
                (int)PipelineState.Transcribing,
                (int)PipelineState.Stopping)
            != (int)PipelineState.Stopping)
        {
            DeckleWhispSource.Log.TranscribeSkipped(((PipelineState)Volatile.Read(ref _state)).ToString());
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.StateLost);
            return null;
        }

        RaiseStatus(StatusPhase.Transcribing, Loc.Get("Status_Transcribing"));

        DeckleWhispSource.Log.StreamingDrained();
        if (OperationalLogAdmission.IsDetailEnabled(
                OperationalLogActivity.Transcription,
                DeckleWhispSource.Log,
                EventLevel.Verbose,
                (EventKeywords)Keywords.Pipeline))
        {
            double takeAudioSec = (float)capture.Pcm.Length / 16_000f;
            DeckleWhispSource.Log.StreamingDrainedDetail(
                consumed.NUtterances,
                takeAudioSec,
                consumed.TotalMs,
                TextMetrics.CountWords(consumed.Text),
                consumed.NSegments);
        }

        if (string.IsNullOrWhiteSpace(consumed.Text))
        {
            RaiseStatus(StatusPhase.Ready, Loc.Get("Status_Ready"));
            string reason = !consumed.Incomplete ? TakeEndReasons.NoText
                : consumed.NUtterances == 0 ? TakeEndReasons.ModelNotReady
                : TakeEndReasons.TranscriptionFailed;
            FinishTake(TranscriptionOutcome.None, reason);
            return null;
        }

        float[] raw = capture.Pcm;
        float[] backendAudio = consumed.BackendAudio ?? raw;

        if (rewriteTake.Rewriter is { } rewriter
            && rewriteTake.Plan.Highest(consumed.Text.Length) is not null)
            rewriter.Complete();

        return new PipelineProduction(
            RawText:           consumed.Text,
            RawAudio:          raw,
            BackendAudio:      backendAudio,
            TotalTranscribeMs: consumed.TotalMs,
            InitMs:            consumed.InitMs,
            NSegments:         consumed.NSegments,
            StreamingRewrite:  new StreamingRewrite(rewriteTake.Plan, rewriteTake.Rewriter));
    }

    private SegmentedTranscriptionSession<StreamingConsumeResult> StartSegmentedTranscription(
        SegmentedTranscriptionPolicy policy,
        CancellationToken drainCt,
        Task<bool> primeTask)
    {
        SegmenterSettings segCfg = _host.Transcription.Streaming.Segmenter;
        DeckleWhispSource.Log.StreamingPipelineStarted();

        (SileroVad? vad, SileroVadOptions vadOptions) = PrepareSpeechTrim();
        VoiceJudge? judge = _voiceJudges();
        if (judge is null)
            DeckleWhispSource.Log.SegmenterUncut();
        DeckleWhispSource.Log.SegmenterSettingsSnapshot(
            segCfg.EffectiveCutSilenceMs, segCfg.EffectiveParagraphPauseMs,
            SpeechSegmenter.CutMarginMs, SpeechSegmenter.MinSpeechMs, vadOptions.Threshold);

        return new SegmentedTranscriptionSession<StreamingConsumeResult>(
            segCfg,
            vadOptions.Threshold,
            judge,
            (reader, onDequeue) => Task.Run(() => ConsumeUtterancesAsync(
                reader,
                drainCt,
                onDequeue,
                vad,
                vadOptions,
                primeTask,
                policy)));
    }

    private VoiceJudge? CreateSileroJudge()
        => _vadService?.CreateInstance() is { } vad ? new VoiceJudge(vad.SpeechProbability, vad) : null;

    private (SileroVad? Vad, SileroVadOptions Options) PrepareSpeechTrim()
    {
        var trimCfg = _host.Transcription.Streaming.SpeechTrim;
        SileroVad? vad = _vadService?.EnsureReady();
        if (_vadService is not null && vad is null)
            DeckleVadSource.Log.SpeechTrimNotReady();

        var vadOptions = new SileroVadOptions
        {
            Threshold            = trimCfg.Threshold,
            MinSpeechDurationMs  = SpeechSegmenter.MinSpeechMs,
            MinSilenceDurationMs = trimCfg.MinSilenceDurationMs,
            SpeechPadMs          = trimCfg.SpeechPadMs,
        };
        if (vad is not null)
            DeckleVadSource.Log.SpeechTrimSettingsSnapshot(
                vadOptions.Threshold, vadOptions.MinSpeechDurationMs,
                vadOptions.MinSilenceDurationMs, vadOptions.SpeechPadMs);

        return (vad, vadOptions);
    }

    private float[]? TrimSpeech(SileroVad vad, SileroVadOptions vadOptions, float[] samples, int utteranceIndex)
    {
        try
        {
            long trimStart = Stopwatch.GetTimestamp();
            SpeechTrimResult trim = vad.Trim(samples, vadOptions);
            long trimMs = (long)Stopwatch.GetElapsedTime(trimStart).TotalMilliseconds;
            DeckleVadSource.Log.SpeechTrimmed(
                utteranceIndex, samples.Length, trim.Samples.Length, trim.SpeechSegments, trimMs);
            if (trim.SpeechSegments > 0)
            {
                int inMs = samples.Length / 16;
                int keptMs = trim.Samples.Length / 16;
                int leadingMs = trim.FirstSpeechSample / 16;
                int trailingMs = (samples.Length - trim.LastSpeechSample) / 16;
                DeckleVadSource.Log.SpeechTrimBounds(
                    utteranceIndex, inMs, keptMs, leadingMs, trailingMs,
                    Math.Max(0, inMs - keptMs - leadingMs - trailingMs));
            }
            _vadService?.ReportTrimSucceeded();
            return trim.Samples;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _vadService?.ReportTrimFailure(utteranceIndex, ex);
            return null;
        }
    }

    private float[]? TrimSpeechEdges(SileroVad vad, SileroVadOptions vadOptions, float[] samples, int utteranceIndex)
    {
        try
        {
            long trimStart = Stopwatch.GetTimestamp();
            IReadOnlyList<SpeechSegment> segments =
                vad.DetectSpeech(samples, SpeechEdges.OptionsFor(vadOptions));
            float[] kept = SpeechEdges.Slice(samples, segments);
            long trimMs = (long)Stopwatch.GetElapsedTime(trimStart).TotalMilliseconds;
            DeckleVadSource.Log.SpeechTrimmed(
                utteranceIndex, samples.Length, kept.Length, segments.Count, trimMs);
            if (segments.Count > 0)
            {
                int inMs = samples.Length / 16;
                int keptMs = kept.Length / 16;
                int leadingMs = segments[0].StartSample / 16;
                int trailingMs = (samples.Length - segments[^1].EndSample) / 16;
                DeckleVadSource.Log.SpeechTrimBounds(
                    utteranceIndex, inMs, keptMs, leadingMs, trailingMs,
                    Math.Max(0, inMs - keptMs - leadingMs - trailingMs));
            }
            _vadService?.ReportTrimSucceeded();
            return kept;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _vadService?.ReportTrimFailure(utteranceIndex, ex);
            return null;
        }
    }

    private async Task<StreamingConsumeResult> ConsumeUtterancesAsync(
        ChannelReader<Utterance> reader, CancellationToken drainCt, Func<int> onDequeue,
        SileroVad? vad, SileroVadOptions vadOptions, Task<bool> primeTask,
        SegmentedTranscriptionPolicy policy)
    {
        if (!await AwaitPrime(primeTask, "during_recording").ConfigureAwait(false))
        {
            if (policy.StopCaptureOnPrimeFailure)
                StopLiveTakeAfterPrimeFailure();
            int discarded = 0;
            try
            {
                await foreach (var _ in reader.ReadAllAsync(drainCt).ConfigureAwait(false)) discarded++;
            }
            catch (OperationCanceledException) { }
            if (discarded > 0)
                DeckleWhispSource.Log.UtterancesDiscarded("prime_failed", discarded);
            return new StreamingConsumeResult("", 0, 0, 0, 0, null, Incomplete: true);
        }

        var sb = new StringBuilder();
        long totalMs = 0, initMs = 0;
        int nSeg = 0, nUtt = 0;

        bool pendingParagraph = false;

        string? previousTail = null;
        bool incomplete = false;
        int skipped = 0;

        var pp = _host.Audio.Preprocessing;
        bool applyPreprocessing = policy.ApplyPreprocessing && pp.Enabled;
        List<float[]>? backendChunks = (applyPreprocessing || vad is not null) ? new List<float[]>() : null;

        await foreach (Utterance u in reader.ReadAllAsync(drainCt).ConfigureAwait(false))
        {
            drainCt.ThrowIfCancellationRequested();
            nUtt++;
            pendingParagraph |= u.StartsParagraph;
            int backlogAfter = onDequeue();

            var ctx = new TranscriptionContext(
                previousTail ?? "",
                EmitPreamble:          nUtt == 1,
                TimelineOffsetSec:     u.StartSec,
                ContinuesPreviousCall: !string.IsNullOrEmpty(previousTail));

            float[] samples = u.Samples;
            if (applyPreprocessing)
            {
                var processed = TranscriptionPreprocessor.Process(u.Samples, pp);
                samples = processed.Pcm;
                DeckleWhispSource.Log.TranscriptionPreprocessed(
                    processed.InputRmsDbfs, processed.OutputRmsDbfs, processed.MakeupGainDb, processed.OutputPeak);
            }
            if (vad is not null)
            {
                float[]? trimmed = TrimSpeech(vad, vadOptions, samples, u.Index);
                if (trimmed is null)
                {
                    vad = null;
                }
                else if (trimmed.Length == 0)
                {
                    DeckleVadSource.Log.UtteranceDroppedNoSpeech(u.Index);
                    continue;
                }
                else
                {
                    samples = trimmed;
                }
            }
            backendChunks?.Add(samples);

            int speechSamples = samples.Length;

            float[] backendSamples = TrailingNoisePad.Append(samples);

            if (OperationalLogAdmission.IsDetailEnabled(
                    OperationalLogActivity.Transcription,
                    DeckleWhispSource.Log,
                    EventLevel.Verbose,
                    (EventKeywords)Keywords.Pipeline))
            {
                var (rmsDbfs, peakDbfs) = SampleLevels.Measure(samples);
                DeckleWhispSource.Log.UtteranceSentToBackend(
                    u.Index, speechSamples / 16, rmsDbfs, peakDbfs, TrailingNoisePad.PadMs);
            }

            TranscriptionResult result;
            try
            {
                result = await _backend.TranscribeAsync(
                    backendSamples,
                    seg => NewSegment?.Invoke(seg),
                    drainCt,
                    ctx).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                if (skipped++ == 0)
                    DeckleWhispSource.Log.UtteranceSkipped(u.Index, ExceptionTypeName.Of(ex), ex.Message);
                else
                    DeckleWhispSource.Log.UtteranceSkippedRepeat(u.Index, ExceptionTypeName.Of(ex), ex.Message);
                incomplete = true;
                previousTail = null;
                continue;
            }

            if (result.ResultCode != 0 && !result.Aborted)
            {
                string cause = $"{result.ErrorReason ?? "native_error"} result_code={result.ResultCode}";
                if (skipped++ == 0)
                    DeckleWhispSource.Log.UtteranceSkipped(u.Index, "", cause);
                else
                    DeckleWhispSource.Log.UtteranceSkippedRepeat(u.Index, "", cause);
                incomplete = true;
                previousTail = null;
                continue;
            }

            if (skipped > 0)
            {
                DeckleWhispSource.Log.UtterancesRecovered(skipped);
                skipped = 0;
            }

            totalMs += result.TotalDurationMs;
            initMs  += result.InitDurationMs;
            nSeg    += result.Segments.Count;

            if (policy.RejectIncompleteResults && !IsFileTranscriptionResultUsable(result))
            {
                incomplete = true;
                previousTail = null;
                DeckleWhispSource.Log.ConsumerUtterance(
                    u.Index, result.TotalDurationMs, 0,
                    result.Segments.Count, backlogAfter, result.Aborted);
                continue;
            }

            string text = result.FullText?.Trim() ?? "";

            if (text.Length > 0)
            {
                PhantomUtteranceFilter.Verdict verdict = PhantomUtteranceFilter.Evaluate(
                    result.Segments, speechSamples / 16_000.0);
                if (verdict.Rejected)
                {
                    DeckleWhispSource.Log.UtterancePhantomRejected(
                        u.Index, verdict.Reason, (int)(speechSamples * 1000L / 16_000),
                        verdict.TextTokens, verdict.TokensPerSecond,
                        verdict.AverageProbability, verdict.MinimumProbability);
                    DeckleWhispSource.Log.ConsumerUtterance(
                        u.Index, result.TotalDurationMs, 0,
                        result.Segments.Count, backlogAfter, result.Aborted);
                    previousTail = null;
                    continue;
                }
            }

            if (text.Length > 0)
            {
                bool startsParagraph = pendingParagraph && sb.Length > 0;
                pendingParagraph = false;
                if (sb.Length > 0) sb.Append(startsParagraph ? "\n\n" : " ");
                sb.Append(text);
                UtteranceTranscribed?.Invoke(new TranscribedUtterance(u.Index, text, startsParagraph));
                RaiseTranscriptChanged(
                    policy.DeliveredText?.Invoke() ?? sb.ToString(),
                    TranscriptChangeKind.Appended);
            }

            DeckleWhispSource.Log.ConsumerUtterance(
                u.Index, result.TotalDurationMs, TextMetrics.CountWords(text),
                result.Segments.Count, backlogAfter, result.Aborted);

            previousTail = result.Aborted ? null : TailOf(text);
        }

        float[]? backendAudio = backendChunks is null ? null : ConcatSamples(backendChunks);
        return new StreamingConsumeResult(
            sb.ToString(), totalMs, initMs, nSeg, nUtt, backendAudio, incomplete);
    }

    internal static float[] ConcatSamples(List<float[]> chunks)
    {
        int total = 0;
        for (int i = 0; i < chunks.Count; i++) total += chunks[i].Length;

        var flat = new float[total];
        int offset = 0;
        for (int i = 0; i < chunks.Count; i++)
        {
            Array.Copy(chunks[i], 0, flat, offset, chunks[i].Length);
            offset += chunks[i].Length;
        }
        return flat;
    }

    private const int PrimingTailWords = 30;
    private static string TailOf(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        string[] words = text.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        if (words.Length <= PrimingTailWords) return text.Trim();
        return string.Join(' ', words[^PrimingTailWords..]);
    }

    private readonly record struct StreamingConsumeResult(
        string Text, long TotalMs, long InitMs, int NSegments, int NUtterances,
        float[]? BackendAudio, bool Incomplete);

    private readonly record struct SegmentedTranscriptionPolicy(
        bool ApplyPreprocessing,
        bool RejectIncompleteResults,
        bool StopCaptureOnPrimeFailure = false,
        Func<string?>? DeliveredText = null);

    internal static bool IsFileTranscriptionResultUsable(TranscriptionResult result) =>
        !result.Aborted && result.ResultCode == 0;
}
