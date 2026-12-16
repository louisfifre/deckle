using Deckle.Audio;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Transcription;
using Deckle.Vad;
using Deckle.Localization;

namespace Deckle.Transcription;

public sealed partial class TranscriptionEngine
{
    private async Task<PipelineProduction?> ProduceMonolithicAsync(
        CancellationToken producerCt, Task<bool> primeTask)
    {
        (SileroVad? vad, SileroVadOptions vadOptions) = PrepareSpeechTrim();

        CaptureResult capture = _capture.Record(_recordingHost, producerCt);
        _recordDrainDuration = capture.DrainDuration;

        if (capture.Outcome == CaptureOutcome.MicError)
        {
            var (title, body) = LocalizeMicError(MicErrorKind.Unavailable, capture.ErrorCode);
            OpenMicrophoneIncident("capture", capture.ErrorCode);
            EmitUserFeedback(FB_ERROR, title, body, FB_REPLACEMENT);
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.MicrophoneError);
            return null;
        }

        if (capture.Outcome == CaptureOutcome.CapHit)
        {
            if (Interlocked.CompareExchange(
                    ref _state,
                    (int)PipelineState.Stopping,
                    (int)PipelineState.Recording)
                == (int)PipelineState.Recording)
            {
                _stopToPipelineSw = System.Diagnostics.Stopwatch.StartNew();
            }
        }

        float[] audio = capture.Pcm;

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

        bool primed = await AwaitPrime(primeTask, "at_stop").ConfigureAwait(false);
        if (!primed && ReadPrimeFailure() == PrimeFailure.TestFailed)
        {
            EmitTranscriptionUnavailable();
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.TranscriptionUnavailable);
            return null;
        }

        if (!_backend.IsModelLoaded)
        {
            DeckleWhispSource.Log.TakeDropped("model_not_loaded");
            RaiseStatus(StatusPhase.ModelNotReady, Loc.Get("Status_ModelNotReady"));
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.ModelNotLoaded);
            return null;
        }

        if (audio.Length == 0)
        {
            DeckleWhispSource.Log.TranscribeEmpty();
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.EmptyAudio);
            return null;
        }

        if (_stopToPipelineSw is { IsRunning: true }) _stopToPipelineSw.Stop();

        float[] backendAudio = audio;
        var pp = _host.Audio.Preprocessing;
        if (pp.Enabled)
        {
            var processed = TranscriptionPreprocessor.Process(audio, pp);
            backendAudio = processed.Pcm;
            DeckleWhispSource.Log.TranscriptionPreprocessed(
                processed.InputRmsDbfs, processed.OutputRmsDbfs, processed.MakeupGainDb, processed.OutputPeak);
        }

        float[] decodedAudio = backendAudio;
        if (vad is not null)
        {
            float[]? trimmed = TrimSpeechEdges(vad, vadOptions, backendAudio, utteranceIndex: 0);
            if (trimmed is { Length: > 0 })
            {
                backendAudio = trimmed;
                decodedAudio = TrailingNoisePad.Append(trimmed);
            }
        }

        TranscriptionResult? consumed =
            await ConsumeMonolithicAudioAsync(decodedAudio, producerCt).ConfigureAwait(false);
        if (consumed is null)
            return null;

        TranscriptionResult result = consumed;

        string fullText = result.FullText;
        int nSeg = result.Segments.Count;

        DeckleWhispSource.Log.TranscribeCompleted();
        DeckleWhispSource.Log.TranscribeCompleteDetail(result.TotalDurationMs, nSeg, fullText.Length);

        if (string.IsNullOrWhiteSpace(fullText))
        {
            RaiseStatus(StatusPhase.Ready, Loc.Get("Status_Ready"));
            FinishTake(TranscriptionOutcome.None, TakeEndReasons.NoText);
            return null;
        }

        return new PipelineProduction(
            RawText:           fullText,
            RawAudio:          audio,
            BackendAudio:      backendAudio,
            TotalTranscribeMs: result.TotalDurationMs,
            InitMs:            result.InitDurationMs,
            NSegments:         nSeg);
    }
}
