using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Deckle.Inference.Onnx;

public sealed class OnnxModelSession : IDisposable
{
    private readonly SessionOptions _options;
    private readonly InferenceSession _session;

    public OnnxModelSession(string modelPath)
        : this(modelPath, OnnxSessionOptions.Cpu())
    {
    }

    public OnnxModelSession(string modelPath, OnnxSessionOptions sessionOptions)
    {
        ArgumentNullException.ThrowIfNull(sessionOptions);

        bool onDevice = sessionOptions.Target == OnnxExecutionTarget.DirectMl;
        var options = new SessionOptions { ExecutionMode = ExecutionMode.ORT_SEQUENTIAL, EnableCpuMemArena = false };
        try
        {
            if (onDevice)
            {
                // DirectML supports neither parallel execution nor the memory pattern optimization; the runtime refuses the session.
                options.EnableMemoryPattern = false;
                options.AppendExecutionProvider_DML(sessionOptions.AdapterIndex);
            }
            else
            {
                options.IntraOpNumThreads = sessionOptions.ThreadCount;
                options.InterOpNumThreads = 1;
            }
            _session = new InferenceSession(modelPath, options);
        }
        catch (Exception ex)
        {
            options.Dispose();
            if (onDevice && ex is OnnxRuntimeException)
                throw new OnnxDeviceUnavailableException(sessionOptions.Target, ex);
            throw;
        }
        _options = options;
    }

    public IReadOnlyList<OnnxTensorInfo> Inputs => Describe(_session.InputMetadata);
    public IReadOnlyList<OnnxTensorInfo> Outputs => Describe(_session.OutputMetadata);

    private static OnnxTensorInfo[] Describe(IReadOnlyDictionary<string, NodeMetadata> metadata) =>
        metadata.Select(p => new OnnxTensorInfo(p.Key, MapElementType(p.Value), p.Value.Dimensions)).ToArray();

    private static OnnxElementType MapElementType(NodeMetadata node) => node.ElementDataType switch
    {
        TensorElementType.Float => OnnxElementType.Float,
        TensorElementType.Float16 => OnnxElementType.Float16,
        TensorElementType.Int64 => OnnxElementType.Int64,
        _ => OnnxElementType.Other,
    };

    public IReadOnlyList<OnnxTensorOutput> RunNamed(IReadOnlyList<OnnxTensorInput> inputs, IReadOnlyList<string> outputNames)
    {
        var values = new NamedOnnxValue[inputs.Count];
        for (int i = 0; i < inputs.Count; i++)
            values[i] = inputs[i].ToNamedValue();

        using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results = _session.Run(values, outputNames);

        var outputs = new OnnxTensorOutput[results.Count];
        int o = 0;
        foreach (DisposableNamedOnnxValue result in results)
            outputs[o++] = ReadOutput(result);
        return outputs;
    }

    private OnnxTensorOutput ReadOutput(DisposableNamedOnnxValue result)
    {
        switch (_session.OutputMetadata[result.Name].ElementDataType)
        {
            case TensorElementType.Int64:
            {
                Tensor<long> t = result.AsTensor<long>();
                return new OnnxTensorOutput(result.Name, ShapeOf(t), null, t.ToArray());
            }
            case TensorElementType.Int32:
            {
                Tensor<int> t = result.AsTensor<int>();
                var longs = new long[t.Length];
                int i = 0;
                foreach (int v in t)
                    longs[i++] = v;
                return new OnnxTensorOutput(result.Name, ShapeOf(t), null, longs);
            }
            case TensorElementType.Float16:
            {
                Tensor<Float16> t = result.AsTensor<Float16>();
                var floats = new float[t.Length];
                int i = 0;
                foreach (Float16 h in t)
                    floats[i++] = (float)h;
                return new OnnxTensorOutput(result.Name, ShapeOf(t), floats, null);
            }
            default:
            {
                Tensor<float> t = result.AsTensor<float>();
                return new OnnxTensorOutput(result.Name, ShapeOf(t), t.ToArray(), null);
            }
        }
    }

    private static int[] ShapeOf<T>(Tensor<T> tensor) => tensor.Dimensions.ToArray();
    public IReadOnlyList<float[]> Run(IReadOnlyList<OnnxTensorInput> inputs)
    {
        var values = new NamedOnnxValue[inputs.Count];
        for (int i = 0; i < inputs.Count; i++)
            values[i] = inputs[i].ToNamedValue();

        using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results = _session.Run(values);

        var outputs = new float[results.Count][];
        int o = 0;
        foreach (DisposableNamedOnnxValue result in results)
            outputs[o++] = result.AsTensor<float>().ToArray();
        return outputs;
    }

    public void Run(IReadOnlyList<OnnxTensorInput> inputs, IReadOnlyList<float[]> destinations)
    {
        var values = new NamedOnnxValue[inputs.Count];
        for (int i = 0; i < inputs.Count; i++)
            values[i] = inputs[i].ToNamedValue();

        using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results = _session.Run(values);

        int o = 0;
        foreach (DisposableNamedOnnxValue result in results)
        {
            ReadOnlySpan<float> src = ((DenseTensor<float>)result.AsTensor<float>()).Buffer.Span;
            float[] dest = destinations[o++];
            src.Slice(0, Math.Min(src.Length, dest.Length)).CopyTo(dest);
        }
    }

    public void Dispose()
    {
        _session.Dispose();
        _options.Dispose();
    }
}


