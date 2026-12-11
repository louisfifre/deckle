using System.Text.Json;

namespace Deckle.Viewer.Door;

public enum DoorState { Ready, Missing, UnknownVersion }

// A picture as the door gives it: the block's own size, and the upright size
// of the whole picture, which is larger when the block was asked smaller.
public sealed record DoorPicture(string Format, int Width, int Height, int FullWidth, int FullHeight, byte[] Pixels)
{
    public bool IsWhole => Width == FullWidth && Height == FullHeight;
}

public sealed record DoorFolder(IReadOnlyList<string> Files, int At);

// Kind is a name that stays the same from one door version to the next
// (bad_path, bad_argument, unreadable, undecodable, panic); the message, for
// the log only, names the file.
public sealed record DoorFailure(string Kind, string Message)
{
    internal static DoorFailure? Read(JsonElement root) =>
        root.TryGetProperty("error", out JsonElement e)
            ? new DoorFailure(e.GetProperty("kind").GetString() ?? "", e.GetProperty("message").GetString() ?? "")
            : null;
}

public readonly record struct DoorResult<T>(T? Value, DoorFailure? Failure) where T : class
{
    public static DoorResult<T> Ok(T value) => new(value, null);
    public static DoorResult<T> Fail(DoorFailure failure) => new(null, failure);
}
