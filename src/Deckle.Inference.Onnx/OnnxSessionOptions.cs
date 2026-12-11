namespace Deckle.Inference.Onnx;

public sealed record OnnxSessionOptions
{
    public OnnxExecutionTarget Target { get; private init; } = OnnxExecutionTarget.Cpu;

    public int ThreadCount { get; private init; } = 1;

    // For DirectML, the adapter index follows the DXGI enumeration order.
    public int AdapterIndex { get; private init; }

    public static OnnxSessionOptions Cpu(int threadCount = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(threadCount, 1);
        return new OnnxSessionOptions { Target = OnnxExecutionTarget.Cpu, ThreadCount = threadCount };
    }

    public static OnnxSessionOptions DirectMl(int adapterIndex = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(adapterIndex);
        return new OnnxSessionOptions { Target = OnnxExecutionTarget.DirectMl, AdapterIndex = adapterIndex };
    }
}
