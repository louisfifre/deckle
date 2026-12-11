using System.Runtime.InteropServices;
using System.Text.Json;

namespace Deckle.Viewer.Door;

// The door to the kit's picture bricks (mere_door.dll, crate mere-door of
// mere-ui, ADR-0012). A path goes in; one JSON text and one pixel block come
// out, both owned by the door until they are given back through it, so each
// call copies what it needs and frees in a finally. Nothing else is shared:
// no structure layout, no enumeration numbering, no allocator.
//
// Every call may run on any thread and returns when its work is done: the
// window calls it away from the thread that draws.
public static partial class PictureDoor
{
    private const string Library = "mere_door";

    // The one version of the door this code knows. Another one is refused
    // instead of being read the wrong way.
    public const uint KnownVersion = 1;

    [LibraryImport(Library, EntryPoint = "mere_door_version")]
    private static partial uint VersionNative();

    [LibraryImport(Library, EntryPoint = "mere_door_picture", StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial nint PictureNative(string path, uint maxWidth, uint maxHeight, byte** pixels, nuint* length);

    [LibraryImport(Library, EntryPoint = "mere_door_folder", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint FolderNative(string path);

    [LibraryImport(Library, EntryPoint = "mere_door_free_text")]
    private static partial void FreeText(nint text);

    [LibraryImport(Library, EntryPoint = "mere_door_free_pixels")]
    private static unsafe partial void FreePixels(byte* pixels, nuint length);

    // Whether the door is there and speaks the version this code knows.
    public static DoorState Check()
    {
        try
        {
            return VersionNative() == KnownVersion ? DoorState.Ready : DoorState.UnknownVersion;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return DoorState.Missing;
        }
    }

    // The picture of the file, upright, within maxWidth x maxHeight (0: no
    // bound on that side), as premultiplied BGRA rows from the top.
    public static unsafe DoorResult<DoorPicture> Picture(string path, uint maxWidth, uint maxHeight)
    {
        byte* pixels = null;
        nuint length = 0;
        nint text = PictureNative(path, maxWidth, maxHeight, &pixels, &length);
        try
        {
            using JsonDocument json = JsonDocument.Parse(Marshal.PtrToStringUTF8(text) ?? "{}");
            JsonElement root = json.RootElement;
            if (DoorFailure.Read(root) is { } failure) return DoorResult<DoorPicture>.Fail(failure);
            byte[] block = new byte[(int)length];
            Marshal.Copy((nint)pixels, block, 0, block.Length);
            return DoorResult<DoorPicture>.Ok(new DoorPicture(
                root.GetProperty("format").GetString() ?? "",
                root.GetProperty("width").GetInt32(),
                root.GetProperty("height").GetInt32(),
                root.GetProperty("full_width").GetInt32(),
                root.GetProperty("full_height").GetInt32(),
                block));
        }
        finally
        {
            FreePixels(pixels, length);
            FreeText(text);
        }
    }

    // The pictures of the folder that holds the file, in Explorer's order,
    // and the file's place among them.
    public static DoorResult<DoorFolder> Folder(string path)
    {
        nint text = FolderNative(path);
        try
        {
            using JsonDocument json = JsonDocument.Parse(Marshal.PtrToStringUTF8(text) ?? "{}");
            JsonElement root = json.RootElement;
            if (DoorFailure.Read(root) is { } failure) return DoorResult<DoorFolder>.Fail(failure);
            string[] files = root.GetProperty("files").EnumerateArray().Select(f => f.GetString() ?? "").ToArray();
            return DoorResult<DoorFolder>.Ok(new DoorFolder(files, root.GetProperty("at").GetInt32()));
        }
        finally
        {
            FreeText(text);
        }
    }
}
