namespace Deckle.Lighting;

public readonly record struct LightColor
{
    private const int BytesToDeep = 257;

    public LightColor(byte r, byte g, byte b)
    {
        R16 = (ushort)(r * BytesToDeep);
        G16 = (ushort)(g * BytesToDeep);
        B16 = (ushort)(b * BytesToDeep);
    }

    public static LightColor From16Bit(ushort r, ushort g, ushort b)
        => new() { R16 = r, G16 = g, B16 = b };

    public ushort R16 { get; private init; }
    public ushort G16 { get; private init; }
    public ushort B16 { get; private init; }

    public byte R => ToByte(R16);
    public byte G => ToByte(G16);
    public byte B => ToByte(B16);

    public static LightColor Black => new(0, 0, 0);
    public static LightColor White => new(255, 255, 255);
    public static LightColor Red   => new(255, 0,   0);
    public static LightColor Green => new(0,   255, 0);
    public static LightColor Blue  => new(0,   0,   255);

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    private static byte ToByte(ushort deep)
        => (byte)((deep + BytesToDeep / 2) / BytesToDeep);
}
