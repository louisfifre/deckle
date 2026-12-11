using System.Buffers.Binary;
using System.Text;

namespace Deckle.Browser;

public static class WebApps
{
    public const string Switch = "--app";

    // Windows caps an AppUserModelID at 128 characters
    private const int MaxAppUserModelIdLength = 128;
    private const string AppUserModelIdPrefix = "Deckle.Browser.WebApp.";

    public static Uri? AddressFromArguments(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count - 1; i++)
        {
            if (!string.Equals(args[i], Switch, StringComparison.OrdinalIgnoreCase)) continue;
            return IsAppAddress(args[i + 1], out Uri? address) ? address : null;
        }
        return null;
    }

    public static bool IsAppAddress(string text, out Uri? address)
    {
        address = Uri.TryCreate(text, UriKind.Absolute, out Uri? uri)
                  && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri
            : null;
        return address is not null;
    }

    public static string Key(Uri address)
    {
        var key = new StringBuilder(address.Scheme).Append('-').Append(address.IdnHost.ToLowerInvariant());
        if (!address.IsDefaultPort) key.Append('-').Append(address.Port);
        for (int i = 0; i < key.Length; i++)
            if (!char.IsAsciiLetterOrDigit(key[i]) && key[i] is not '.' and not '-') key[i] = '-';
        return key.ToString();
    }

    public static string AppUserModelId(Uri address)
    {
        string id = AppUserModelIdPrefix + Key(address);
        return id.Length <= MaxAppUserModelIdLength ? id : id[..MaxAppUserModelIdLength];
    }

    public static string ShortcutArguments(Uri address) => $"{Switch} \"{address.AbsoluteUri}\"";

    public static string ShortcutName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new([.. name.Select(c => Array.IndexOf(invalid, c) >= 0 ? ' ' : c)]);
        return cleaned.Trim().TrimEnd('.');
    }

    public static IReadOnlyList<string> SplitArguments(string arguments)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;
        bool started = false;
        foreach (char c in arguments)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                started = true;
            }
            else if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (!started) continue;
                tokens.Add(current.ToString());
                current.Clear();
                started = false;
            }
            else
            {
                current.Append(c);
                started = true;
            }
        }
        if (started) tokens.Add(current.ToString());
        return tokens;
    }

    public static Uri? AddressFromShortcut(string target, string arguments, string browserExe) =>
        string.Equals(target, browserExe, StringComparison.OrdinalIgnoreCase)
            ? AddressFromArguments(SplitArguments(arguments))
            : null;

    private static readonly string[] ReservedNames =
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(1, 9).SelectMany(i => new[] { "COM" + i, "LPT" + i })];

    public static string? ValidShortcutName(string typed)
    {
        string name = ShortcutName(typed);
        if (name.Length == 0) return null;
        string stem = name.Split('.')[0].TrimEnd();
        return ReservedNames.Contains(stem, StringComparer.OrdinalIgnoreCase) ? null : name;
    }

    public static byte[]? IcoFromPng(byte[] png)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (png.Length < 24 || !png.AsSpan(0, 8).SequenceEqual(signature)) return null;
        uint width = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16, 4));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20, 4));

        const int headerSize = 6 + 16;
        var ico = new byte[headerSize + png.Length];
        Span<byte> span = ico;
        BinaryPrimitives.WriteUInt16LittleEndian(span[2..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], 1);
        span[6] = width >= 256 ? (byte)0 : (byte)width;
        span[7] = height >= 256 ? (byte)0 : (byte)height;
        BinaryPrimitives.WriteUInt16LittleEndian(span[10..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(span[12..], 32);
        BinaryPrimitives.WriteUInt32LittleEndian(span[14..], (uint)png.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(span[18..], headerSize);
        png.CopyTo(span[headerSize..]);
        return ico;
    }
}
