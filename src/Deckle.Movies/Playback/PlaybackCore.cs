using System.Runtime.InteropServices;

namespace Deckle.Movies;

internal static partial class PlaybackCore
{
    [LibraryImport("deckle_playback_ffi", EntryPoint = "deckle_playback_describe_file", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint DescribeFileNative(string utf8Path);

    [LibraryImport("deckle_playback_ffi", EntryPoint = "deckle_playback_free_text")]
    private static partial void FreeText(nint text);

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
