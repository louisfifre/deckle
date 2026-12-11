using System.Text;

namespace Deckle.Shell.Taskbar;

// Pipe format: one compact UTF-8 JSON per line ending in \n, byte mode; message-mode short reads give ERROR_MORE_DATA.
internal static class JsonLineFraming
{
    public static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static byte[] Frame(string json)
    {
        if (json.Contains('\n') || json.Contains('\r'))
            throw new ArgumentException("A message is one line; compact the JSON first.", nameof(json));
        return Utf8.GetBytes(json + "\n");
    }
}

