namespace Deckle.Vision;

public sealed record FrameFailure(string Stage, int Hr, string ExType, string ExMessage)
{
    public static readonly FrameFailure Unknown = new("unknown", 0, "", "");
}
