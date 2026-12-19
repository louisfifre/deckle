using System;

namespace Deckle.Inference.Onnx;

public sealed class OnnxDeviceUnavailableException : Exception
{
    public OnnxDeviceUnavailableException(OnnxExecutionTarget target, Exception inner)
        : base($"The {target} execution provider could not create the session: {inner.Message}", inner)
    {
        Target = target;
    }

    public OnnxExecutionTarget Target { get; }
}
