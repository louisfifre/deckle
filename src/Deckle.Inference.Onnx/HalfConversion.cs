using System;

namespace Deckle.Inference.Onnx;

internal static class HalfConversion
{
    public static ushort[] ToBits(float[] values)
    {
        var bits = new ushort[values.Length];
        for (int i = 0; i < values.Length; i++)
            bits[i] = BitConverter.HalfToUInt16Bits((Half)values[i]);
        return bits;
    }

}


