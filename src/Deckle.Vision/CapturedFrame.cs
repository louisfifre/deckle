namespace Deckle.Vision;

public readonly struct CapturedFrame
{
    public nint TexturePtr { get; }

    public int Width { get; }

    public int Height { get; }

    public long TimestampTicks { get; }

    public CapturedFrame(nint texturePtr, int width, int height, long timestampTicks)
    {
        TexturePtr     = texturePtr;
        Width          = width;
        Height         = height;
        TimestampTicks = timestampTicks;
    }
}
