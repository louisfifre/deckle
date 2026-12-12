using System.Buffers.Binary;
using System.Text;

namespace Deckle.Browser;

// ─── Web apps ────────────────────────────────────────────────────────────────
//
// A site installed as an application: a Start menu entry that runs
// DeckleBrowser.exe --app <address>, which opens the site in a window of its
// own, with no panel. The app is its address: what the taskbar groups it by,
// where its icon is kept and its window placement all follow from the site's
// origin, so nothing else is stored and one site makes one app.
public static class WebApps
{
    /// <summary>The command line switch that opens an address as an app.</summary>
    public const string Switch = "--app";

    // Windows caps an AppUserModelID at 128 characters.
    private const int MaxAppUserModelIdLength = 128;
    private const string AppUserModelIdPrefix = "Deckle.Browser.WebApp.";

    /// <summary>The address after <see cref="Switch"/> in a command line,
    /// when it is an absolute http or https address; null otherwise, so a
    /// shortcut can never open a file, a script or another scheme as an app.</summary>
    public static Uri? AddressFromArguments(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count - 1; i++)
        {
            if (!string.Equals(args[i], Switch, StringComparison.OrdinalIgnoreCase)) continue;
            return IsAppAddress(args[i + 1], out Uri? address) ? address : null;
        }
        return null;
    }

    /// <summary>Whether a text is an address an app can be made of: absolute,
    /// over http or https.</summary>
    public static bool IsAppAddress(string text, out Uri? address)
    {
        address = Uri.TryCreate(text, UriKind.Absolute, out Uri? uri)
                  && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri
            : null;
        return address is not null;
    }

    /// <summary>The app's key: its origin as a file-safe name, such as
    /// "https-example.com-8443". Its icon file and window placement are named
    /// after it.</summary>
    public static string Key(Uri address)
    {
        var key = new StringBuilder(address.Scheme).Append('-').Append(address.IdnHost.ToLowerInvariant());
        if (!address.IsDefaultPort) key.Append('-').Append(address.Port);
        for (int i = 0; i < key.Length; i++)
            if (!char.IsAsciiLetterOrDigit(key[i]) && key[i] is not '.' and not '-') key[i] = '-';
        return key.ToString();
    }

    /// <summary>The identity the taskbar groups the app's window and its Start
    /// menu entry by, apart from Deckle Browser's own.</summary>
    public static string AppUserModelId(Uri address)
    {
        string id = AppUserModelIdPrefix + Key(address);
        return id.Length <= MaxAppUserModelIdLength ? id : id[..MaxAppUserModelIdLength];
    }

    /// <summary>The arguments of the app's shortcut.</summary>
    public static string ShortcutArguments(Uri address) => $"{Switch} \"{address.AbsoluteUri}\"";

    /// <summary>A name the person typed, made a valid file name for the Start
    /// menu entry: characters Windows refuses become spaces, the ends are
    /// trimmed. Empty when nothing is left.</summary>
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

    /// <summary>An .ico file holding one PNG image, as Windows reads them since
    /// Vista: the shortcut and the window take their icon from it. Null when
    /// the bytes are not a PNG.</summary>
    public static byte[]? IcoFromPng(byte[] png)
    {
        // The signature, then the IHDR chunk: its width and height, big-endian.
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (png.Length < 24 || !png.AsSpan(0, 8).SequenceEqual(signature)) return null;
        uint width = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16, 4));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20, 4));

        const int headerSize = 6 + 16;
        var ico = new byte[headerSize + png.Length];
        Span<byte> span = ico;
        BinaryPrimitives.WriteUInt16LittleEndian(span[2..], 1);       // type: icon
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], 1);       // one image
        span[6] = width >= 256 ? (byte)0 : (byte)width;               // 0 means 256
        span[7] = height >= 256 ? (byte)0 : (byte)height;
        BinaryPrimitives.WriteUInt16LittleEndian(span[10..], 1);      // planes
        BinaryPrimitives.WriteUInt16LittleEndian(span[12..], 32);     // bits per pixel
        BinaryPrimitives.WriteUInt32LittleEndian(span[14..], (uint)png.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(span[18..], headerSize);
        png.CopyTo(span[headerSize..]);
        return ico;
    }
}
