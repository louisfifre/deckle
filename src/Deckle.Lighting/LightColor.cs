namespace Deckle.Lighting;

// Generic sRGB colour used as the in-app currency between the
// ambient-lighting pipeline and the light-output drivers. Kept deliberately
// thin : no alpha, no colour-space metadata, no gamma flag. Perceptual work
// happens upstream; each driver converts sRGB to its native representation
// (CIE xy + brightness for Hue REST, 16-bit RGB for Hue Entertainment).
//
// 16 bits per channel since 2026-12-06. The Hue Entertainment stream takes
// 16 bits, and at 8 a dark scene had so few levels that a slow fade reached
// the lamps as steps (Louis, at the lamps). The 8-bit face stays for what
// counts in bytes: a colour built from bytes fills the 16 bits the way the
// stream always did (0xAB becomes 0xABAB), and R, G and B read the nearest
// byte back. Two colours are equal when their 16-bit channels are.
public readonly record struct LightColor
{
    // 0xFF × 257 = 0xFFFF : a byte repeated in both halves of the 16 bits.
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
