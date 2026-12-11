namespace Deckle.Inference.Onnx;

public sealed record OnnxTensorOutput(string Name, int[] Shape, float[]? Floats, long[]? Longs);
