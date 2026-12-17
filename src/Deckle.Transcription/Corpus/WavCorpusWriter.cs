using System.IO;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public static class WavCorpusWriter
{
    private const int    SampleRate     = 16_000;
    private const short  BitsPerSample  = 16;
    private const short  NumChannels    = 1;
    private const string AudioSubfolder = "audio";

    public static string? Write(string transcriptionId, float[] audio)
    {
        if (audio is null || audio.Length == 0) return null;
        if (string.IsNullOrWhiteSpace(transcriptionId)) return null;

        string root = CorpusPaths.GetDirectoryPath();

        try
        {
            string audioDir = Path.Combine(root, AudioSubfolder);
            Directory.CreateDirectory(audioDir);

            string fileName = transcriptionId + ".wav";
            string path = Path.Combine(audioDir, fileName);
            WritePcm16(path, audio);

            int failures = Interlocked.Exchange(ref s_failures, 0);
            if (failures > 0)
                DeckleWhispSource.Log.CorpusAudioWriteRecovered(failures);
            return fileName;
        }
        catch (Exception ex)
        {
            if (Interlocked.Increment(ref s_failures) == 1)
                DeckleWhispSource.Log.CorpusAudioWriteFailed(ExceptionTypeName.Of(ex), ex.Message);
            else
                DeckleWhispSource.Log.CorpusAudioWriteRetryFailed(ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
    }

    private static int s_failures;

    private static void WritePcm16(string path, float[] audio)
    {
        int byteRate    = SampleRate * NumChannels * (BitsPerSample / 8);
        short blockAlign = (short)(NumChannels * (BitsPerSample / 8));
        int dataBytes   = audio.Length * (BitsPerSample / 8);
        int riffSize    = 36 + dataBytes;

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        using var bw = new BinaryWriter(fs);

        bw.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
        bw.Write(riffSize);
        bw.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });

        bw.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
        bw.Write(16);
        bw.Write((short)1);
        bw.Write(NumChannels);
        bw.Write(SampleRate);
        bw.Write(byteRate);
        bw.Write(blockAlign);
        bw.Write(BitsPerSample);

        bw.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
        bw.Write(dataBytes);

        for (int i = 0; i < audio.Length; i++)
        {
            float s = audio[i];
            if (s >  1f) s =  1f;
            if (s < -1f) s = -1f;
            short v = (short)(s * short.MaxValue);
            bw.Write(v);
        }
    }
}
