using System.Runtime.InteropServices;

namespace Deckle.Movies;

// The one door to the Rust playback core (native/deckle-playback-ffi). One text
// crosses it, JSON, and nothing else is shared: no struct layout, no allocator.
// The core owns the text it answers until it is given back, so DescribeFile
// copies it into a managed string and frees it in a finally.
internal static partial class PlaybackCore
{
    [LibraryImport("deckle_playback_ffi", EntryPoint = "deckle_playback_describe_file", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint DescribeFileNative(string utf8Path);

    [LibraryImport("deckle_playback_ffi", EntryPoint = "deckle_playback_free_text")]
    private static partial void FreeText(nint text);

    // The core's answer for this file, as JSON. Throws DllNotFoundException or
    // EntryPointNotFoundException when the core is not there: FilmReader decides.
    public static string DescribeFile(string path)
    {
        nint answer = DescribeFileNative(path);
        try
        {
            return Marshal.PtrToStringUTF8(answer) ?? "";
        }
        finally
        {
            FreeText(answer);
        }
    }
}
