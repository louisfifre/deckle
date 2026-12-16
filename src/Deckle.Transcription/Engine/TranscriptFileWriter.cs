namespace Deckle.Transcription;

public static class TranscriptFileWriter
{
    public static string Write(string text, string audioFilePath)
    {
        string sourcePath = Path.GetFullPath(audioFilePath);
        string outputDirectory = Path.GetDirectoryName(sourcePath)
            ?? throw new ArgumentException("Audio file path has no parent directory.", nameof(audioFilePath));
        string baseName = Path.GetFileNameWithoutExtension(audioFilePath);
        string target = ResolveTargetPath(baseName, outputDirectory, File.Exists);

        File.WriteAllText(target, text);
        return target;
    }

    internal static string ResolveTargetPath(
        string baseName, string outputDirectory, Func<string, bool> exists)
    {
        string candidate = Path.Combine(outputDirectory, baseName + ".txt");
        if (!exists(candidate))
            return candidate;

        for (int n = 2; ; n++)
        {
            candidate = Path.Combine(outputDirectory, $"{baseName} ({n}).txt");
            if (!exists(candidate))
                return candidate;
        }
    }
}
