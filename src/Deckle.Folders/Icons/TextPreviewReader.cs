using System.Globalization;
using System.Text;

namespace Deckle.Folders;

public static class TextPreviewReader
{
    public const int MaxBytes = 4096;
    public const int MaxLines = 12;

    private static readonly HashSet<string> ProseExtensions =
        new([".md", ".markdown", ".txt"], StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> CodeExtensions =
        new(
        [
            ".cs", ".ps1", ".psm1", ".py", ".js", ".ts", ".tsx", ".json", ".xml", ".yml", ".yaml", ".toml", ".ini",
            ".css", ".html", ".csproj", ".sln", ".sh", ".bat", ".cmd", ".log", ".csv",
        ], StringComparer.OrdinalIgnoreCase);

    public static bool Previews(string path) => IsProse(path) || IsCode(path);

    public static bool IsCode(string path) => CodeExtensions.Contains(Path.GetExtension(path));

    private static bool IsProse(string path) => ProseExtensions.Contains(Path.GetExtension(path));

    public static string? Read(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || !FileContentPresence.IsLocal(file.Attributes)) return null;

            byte[] buffer = new byte[MaxBytes];
            int read;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                       FileShare.ReadWrite | FileShare.Delete, bufferSize: 1, FileOptions.SequentialScan))
            {
                read = stream.ReadAtLeast(buffer, MaxBytes, throwOnEndOfStream: false);
            }
            return Decode(buffer.AsSpan(0, read), truncated: read == MaxBytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    public static string? Decode(ReadOnlySpan<byte> bytes, bool truncated) =>
        Decode(bytes, truncated, SystemAnsi);

    public static string? Decode(ReadOnlySpan<byte> bytes, bool truncated, Encoding ansi)
    {
        string text = DecodeCharacters(bytes, truncated, ansi);
        if (text.Contains('\0')) return null;

        string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        IEnumerable<string> kept = lines
            .Select(l => l.Replace('\t', ' ').TrimEnd())
            .SkipWhile(l => l.Length == 0)
            .Take(MaxLines);
        string preview = string.Join('\n', kept).TrimEnd();
        return preview.Length == 0 ? null : preview;
    }

    private static string DecodeCharacters(ReadOnlySpan<byte> bytes, bool truncated, Encoding ansi)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
            return Utf8(bytes[3..], truncated) ?? ansi.GetString(bytes[3..]);
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
            return Utf16(Encoding.Unicode, bytes[2..]);
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
            return Utf16(Encoding.BigEndianUnicode, bytes[2..]);
        return Utf8(bytes, truncated) ?? ansi.GetString(bytes);
    }

    private static string? Utf8(ReadOnlySpan<byte> bytes, bool truncated)
    {
        if (truncated) bytes = bytes[..CompleteUtf8Length(bytes)];
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    private static int CompleteUtf8Length(ReadOnlySpan<byte> bytes)
    {
        for (int back = 1; back <= Math.Min(3, bytes.Length); back++)
        {
            byte b = bytes[^back];
            if ((b & 0xC0) == 0x80) continue;
            int needed = (b & 0x80) == 0 ? 1 : (b & 0xE0) == 0xC0 ? 2 : (b & 0xF0) == 0xE0 ? 3 : (b & 0xF8) == 0xF0 ? 4 : 1;
            return needed > back ? bytes.Length - back : bytes.Length;
        }
        return bytes.Length;
    }

    private static string Utf16(Encoding encoding, ReadOnlySpan<byte> bytes)
    {
        int length = bytes.Length & ~1;
        if (length >= 2)
        {
            bool bigEndian = encoding.CodePage == Encoding.BigEndianUnicode.CodePage;
            char last = (char)(bigEndian
                ? bytes[length - 2] << 8 | bytes[length - 1]
                : bytes[length - 1] << 8 | bytes[length - 2]);
            if (char.IsHighSurrogate(last)) length -= 2;
        }
        return encoding.GetString(bytes[..length]);
    }

    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly Encoding SystemAnsi = CodePagesEncodingProvider.Instance
        .GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage)
        ?? CodePagesEncodingProvider.Instance.GetEncoding(1252) ?? Encoding.Latin1;
}
