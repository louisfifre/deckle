using System.Buffers.Binary;
using Deckle.Audio;
using Deckle.Vad;
using Xunit;

namespace Deckle.Transcription.Tests;

// Where utterances start and end when Silero says what is voice, on real
// sound: the repository's reference speech, said in a noise whose level never
// settles, like rain in gusts or a road. A system test: it needs the Silero
// model of the maintainer's install, named by DECKLE_SILERO_VAD_MODEL (the
// silero_vad.onnx file), and skips without it. DECKLE_SPEECH_WAV may name a
// longer 16 kHz mono PCM16 recording to say instead of the reference clip.
[Trait("Category", "system")]
public sealed class SileroCutSystemTests
{
    private const int Rate = 16_000;
    private const int FrameSamples = 800; // 50 ms

    private static readonly string ModelFile = Environment.GetEnvironmentVariable("DECKLE_SILERO_VAD_MODEL") ?? "";

    private readonly ITestOutputHelper _output;

    public SileroCutSystemTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void ANoiseThatChangesOpensNoUtterance()
    {
        Assert.SkipUnless(File.Exists(ModelFile), $"No Silero model at '{ModelFile}'.");
        float[] noise = ChangingNoise(60 * Rate, seed: 7);

        _output.WriteLine($"by the level alone: {Describe(UtterancesByLevel(noise))}");
        List<Utterance> found = UtterancesBySilero(noise);

        Assert.Empty(found);
    }

    [Fact]
    public void InANoiseThatChangesEveryWordIsKeptAndTheUtteranceEndsWithTheVoice()
    {
        Assert.SkipUnless(File.Exists(ModelFile), $"No Silero model at '{ModelFile}'.");

        // The voice speaks with pauses of every length the segmenter meets,
        // in the noise; then the noise goes on alone for a minute.
        float[] speech = Dictation(ReadSpeech());
        float[] noise = ChangingNoise(speech.Length + 60 * Rate, seed: 11);
        float[] sound = (float[])noise.Clone();
        for (int i = 0; i < speech.Length; i++) sound[i] += speech[i];

        List<Utterance> found = UtterancesBySilero(sound);
        _output.WriteLine($"voice until {speech.Length / (double)Rate:F2} s");
        _output.WriteLine($"by Silero: {Describe(found)}");
        _output.WriteLine($"by the level alone: {Describe(UtterancesByLevel(sound))}");

        // Lose no word: every frame where the clean voice is audible lies in
        // an utterance.
        double lastVoice = 0;
        for (int f = 0; f + FrameSamples <= speech.Length; f += FrameSamples)
        {
            if (LevelDbfs(speech.AsSpan(f, FrameSamples)) < -45) continue;
            double start = f / (double)Rate, end = (f + FrameSamples) / (double)Rate;
            lastVoice = end;
            Assert.True(
                found.Exists(u => u.StartSec <= start + 1e-6 && end <= u.EndSec + 1e-6),
                $"The voice at {start:F2} s is in no utterance: {Describe(found)}");
        }

        // The noise keeps no utterance open: the last one ends within a second
        // of the voice, and none opens in the minute of noise alone.
        Assert.True(found[^1].EndSec <= lastVoice + 1.0,
            $"An utterance goes on {found[^1].EndSec - lastVoice:F2} s into the noise: {Describe(found)}");
    }

    // The segmenter as a dictation runs it, Silero deciding, with the shipped
    // waits and margins.
    private static List<Utterance> UtterancesBySilero(float[] sound)
    {
        using var vad = new SileroVad(ModelFile);
        var voice = new SileroFrameVoice(
            vad.OpenStream(),
            new LevelFrameVoice(new CaptureSettings().VoiceLevelDbfs),
            ex => throw new InvalidOperationException("Silero failed.", ex));
        return Cut(sound, found => new EnergySegmenter(
            new EnergySegmenterSettings(), voice, new StreamingSettings().MinSpeechMs, found.Add));
    }

    // The same segmenter on the shipped voice level alone, for comparison.
    private static List<Utterance> UtterancesByLevel(float[] sound)
        => Cut(sound, found => new EnergySegmenter(
            new EnergySegmenterSettings(), new CaptureSettings().VoiceLevelDbfs,
            new StreamingSettings().MinSpeechMs, found.Add));

    private static List<Utterance> Cut(float[] sound, Func<List<Utterance>, EnergySegmenter> build)
    {
        var found = new List<Utterance>();
        EnergySegmenter segmenter = build(found);
        for (int f = 0; f + FrameSamples <= sound.Length; f += FrameSamples)
        {
            float[] frame = sound.AsSpan(f, FrameSamples).ToArray();
            segmenter.Push(new CaptureFrame(frame, Rms(frame)));
        }
        segmenter.Flush();
        return found;
    }

    // The speech said with pauses from 0.8 s to 12 s between its copies: shorter
    // and longer than every wait the segmenter applies.
    private static float[] Dictation(float[] speech)
    {
        double[] pauses = speech.Length > 20 * Rate ? [] : [0.8, 2.5, 7, 1.5, 12];
        var sound = new List<float>(speech);
        foreach (double pause in pauses)
        {
            sound.AddRange(new float[(int)(pause * Rate)]);
            sound.AddRange(speech);
        }
        return sound.ToArray();
    }

    // White noise whose level moves between -55 and -25 dBFS, and changes
    // every 0.2 to 2 s.
    private static float[] ChangingNoise(int samples, int seed)
    {
        var random = new Random(seed);
        var noise = new float[samples];
        int i = 0;
        while (i < samples)
        {
            float amplitude = (float)(Math.Pow(10, (-55 + 30 * random.NextDouble()) / 20) * Math.Sqrt(3));
            int length = (int)((0.2 + 1.8 * random.NextDouble()) * Rate);
            for (int end = Math.Min(samples, i + length); i < end; i++)
                noise[i] = amplitude * (float)(2 * random.NextDouble() - 1);
        }
        return noise;
    }

    private static float Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0;
        foreach (float s in samples) sum += s * s;
        return (float)Math.Sqrt(sum / samples.Length);
    }

    private static double LevelDbfs(ReadOnlySpan<float> samples)
    {
        float rms = Rms(samples);
        return rms > 1e-9 ? 20 * Math.Log10(rms) : -180;
    }

    private static string Describe(List<Utterance> utterances)
        => utterances.Count + " utterance(s) " + string.Join(" ",
            utterances.Select(u => $"[{u.StartSec:F2}-{u.EndSec:F2}]"));

    private static float[] ReadSpeech()
    {
        string path = Environment.GetEnvironmentVariable("DECKLE_SPEECH_WAV") is { Length: > 0 } given
            ? given
            : Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds", "speech.wav");
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        int position = 12;
        while (position + 8 <= bytes.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(bytes, position, 4);
            int size = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(position + 4));
            int body = position + 8;
            if (id == "fmt ")
            {
                Assert.Equal(1, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(body + 2)));
                Assert.Equal(Rate, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(body + 4)));
            }
            if (id == "data")
            {
                var pcm = new float[size / 2];
                for (int i = 0; i < pcm.Length; i++)
                    pcm[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(body + 2 * i)) / 32768f;
                return pcm;
            }
            position = body + size + (size & 1);
        }
        throw new InvalidDataException($"{path} has no data chunk.");
    }
}
