namespace Deckle.Inference.Onnx;

public enum OnnxElementType
{
    Other,
    Float,
    Float16,
    Int64,
}

public sealed record OnnxTensorInfo(string Name, OnnxElementType ElementType, int[] Shape);
