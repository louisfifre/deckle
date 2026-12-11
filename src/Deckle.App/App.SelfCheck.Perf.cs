using System.Diagnostics;
using Deckle.Hosting.SelfCheck;
using Deckle.Core;
using Deckle.Transcription;
using Deckle.Transcription.Parakeet;

namespace Deckle.App;

public partial class App
{
    internal const string BenchDictationEnvVar = "DECKLE_BENCH_DICTATION";

    private static async Task<SelfCheckDictation?> MeasureDictationForBenchAsync()
    {
        string? audioPath = Environment.GetEnvironmentVariable(BenchDictationEnvVar);
        if (string.IsNullOrWhiteSpace(audioPath)) return null;

        if (!File.Exists(audioPath))
            return new(SelfCheckDictation.Failed, "audio_file_missing", null, 0, 0);

        const string backendName = "parakeet";
        if (!ParakeetModelPresent())
            return new(SelfCheckDictation.Skipped, SkipSpeechModelMissing, backendName, 0, 0);

        var host = new AppTranscriptionEngineHost();
        var engine = new TranscriptionEngine(host, new ParakeetBackend(host));
        try
        {
            var finished = new TaskCompletionSource<TranscriptionOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
            engine.TranscriptionFinished += outcome => finished.TrySetResult(outcome);

            var clock = Stopwatch.StartNew();
            if (engine.EnqueueFileTranscriptions([audioPath]) == 0)
                return new(SelfCheckDictation.Failed, "not_queued", backendName, 0, 0);
            Task done = await Task.WhenAny(finished.Task, Task.Delay(TimeSpan.FromMinutes(5)));
            clock.Stop();
            if (done != finished.Task)
                return new(SelfCheckDictation.Failed, "timeout", backendName, clock.ElapsedMilliseconds, 0);

            string transcript = Path.ChangeExtension(audioPath, ".txt");
            int chars = File.Exists(transcript) ? (int)new FileInfo(transcript).Length : 0;
            return finished.Task.Result == TranscriptionOutcome.SavedToFile
                ? new(SelfCheckDictation.Ok, null, backendName, clock.ElapsedMilliseconds, chars)
                : new(SelfCheckDictation.Failed, "no_text", backendName, clock.ElapsedMilliseconds, 0);
        }
        finally
        {
            engine.Dispose();
        }
    }
}
