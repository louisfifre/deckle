using System.Reflection;
using System.Runtime.InteropServices;
using Deckle.Diagnostics;

namespace Deckle.Vision;

internal enum FrameSamplerPath
{
    GpuReduction,

    Legacy,
}

public sealed partial class FrameSampler
{
    internal const string PathVariable = "DECKLE_AMBIENT_SAMPLER_PATH";

    internal static FrameSamplerPath DefaultPath { get; set; } = ResolveDefaultPath();

    private static FrameSamplerPath ResolveDefaultPath()
        => string.Equals(
            Environment.GetEnvironmentVariable(PathVariable), "legacy",
            StringComparison.OrdinalIgnoreCase)
            ? FrameSamplerPath.Legacy
            : FrameSamplerPath.GpuReduction;

    internal FrameSamplerPath ActivePath => _path;

    private const string ShaderResourceName = "Deckle.Vision.FrameReduce.cso";

    [StructLayout(LayoutKind.Sequential)]
    private struct ReduceParams
    {
        public uint SrcWidth;
        public uint SrcHeight;
        public uint Cols;
        public uint Rows;
        public uint IsHdr;
        public uint Pad0;
        public uint Pad1;
        public uint Pad2;
    }

    private nint _reduceShader;
    private nint _reduceParams;
    private nint _reduceOutput;
    private nint _reduceOutputUav;
    private const int RingSize = 3;
    private readonly nint[] _ring = new nint[RingSize];
    private readonly long[] _ringTicks = new long[RingSize];
    private readonly long[] _ringSequence = new long[RingSize];
    private readonly bool[] _ringPending = new bool[RingSize];
    private int _ringHead;
    private long _submitted;

    private int _hasPending;

    private int BytesPerCell => _isHdr ? 8 : 4;
    private int GridBytes => _gridCols * _gridRows * BytesPerCell;

    private static byte[] LoadShaderBytecode()
    {
        using var stream = typeof(FrameSampler).Assembly.GetManifestResourceStream(ShaderResourceName)
            ?? throw new InvalidOperationException($"Embedded resource {ShaderResourceName} is missing.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private void CreateReductionResources()
    {
        byte[] bytecode = LoadShaderBytecode();

        unsafe
        {
            var deviceVtbl = *(nint**)_d3dDevice;

            var createComputeShader = (delegate* unmanaged<nint, void*, nuint, nint, nint*, int>)
                deviceVtbl[ScreenCaptureInterop.D3D11Vtbl.Device_CreateComputeShader];
            nint shader;
            fixed (byte* code = bytecode)
            {
                Marshal.ThrowExceptionForHR(
                    createComputeShader(_d3dDevice, code, (nuint)bytecode.Length, 0, &shader));
            }
            _reduceShader = shader;

            var createBuffer = (delegate* unmanaged<nint, ScreenCaptureInterop.D3D11_BUFFER_DESC*,
                    ScreenCaptureInterop.D3D11_SUBRESOURCE_DATA*, nint*, int>)
                deviceVtbl[ScreenCaptureInterop.D3D11Vtbl.Device_CreateBuffer];

            var parameters = new ReduceParams
            {
                SrcWidth = (uint)_sourceWidth,
                SrcHeight = (uint)_sourceHeight,
                Cols = (uint)_gridCols,
                Rows = (uint)_gridRows,
                IsHdr = _isHdr ? 1u : 0u,
            };
            var paramsDesc = new ScreenCaptureInterop.D3D11_BUFFER_DESC
            {
                ByteWidth = (uint)sizeof(ReduceParams),
                Usage = ScreenCaptureInterop.D3D11_USAGE_IMMUTABLE,
                BindFlags = ScreenCaptureInterop.D3D11_BIND_CONSTANT_BUFFER,
            };
            var paramsData = new ScreenCaptureInterop.D3D11_SUBRESOURCE_DATA { pSysMem = (nint)(&parameters) };
            nint paramsBuffer;
            Marshal.ThrowExceptionForHR(createBuffer(_d3dDevice, &paramsDesc, &paramsData, &paramsBuffer));
            _reduceParams = paramsBuffer;

            var outputDesc = new ScreenCaptureInterop.D3D11_BUFFER_DESC
            {
                ByteWidth = (uint)GridBytes,
                Usage = ScreenCaptureInterop.D3D11_USAGE_DEFAULT,
                BindFlags = ScreenCaptureInterop.D3D11_BIND_UNORDERED_ACCESS,
                MiscFlags = ScreenCaptureInterop.D3D11_RESOURCE_MISC_BUFFER_ALLOW_RAW_VIEWS,
            };
            nint output;
            Marshal.ThrowExceptionForHR(createBuffer(_d3dDevice, &outputDesc, null, &output));
            _reduceOutput = output;

            var createUav = (delegate* unmanaged<nint, nint, ScreenCaptureInterop.D3D11_UAV_BUFFER_DESC*, nint*, int>)
                deviceVtbl[ScreenCaptureInterop.D3D11Vtbl.Device_CreateUnorderedAccessView];
            var uavDesc = new ScreenCaptureInterop.D3D11_UAV_BUFFER_DESC
            {
                Format = ScreenCaptureInterop.DXGI_FORMAT_R32_TYPELESS,
                ViewDimension = ScreenCaptureInterop.D3D11_UAV_DIMENSION_BUFFER,
                FirstElement = 0,
                NumElements = (uint)(GridBytes / 4),
                Flags = ScreenCaptureInterop.D3D11_BUFFER_UAV_FLAG_RAW,
            };
            nint uav;
            Marshal.ThrowExceptionForHR(createUav(_d3dDevice, _reduceOutput, &uavDesc, &uav));
            _reduceOutputUav = uav;

            var readbackDesc = new ScreenCaptureInterop.D3D11_BUFFER_DESC
            {
                ByteWidth = (uint)GridBytes,
                Usage = ScreenCaptureInterop.D3D11_USAGE_STAGING,
                CPUAccessFlags = ScreenCaptureInterop.D3D11_CPU_ACCESS_READ,
            };
            for (int slot = 0; slot < RingSize; slot++)
            {
                nint readback;
                Marshal.ThrowExceptionForHR(createBuffer(_d3dDevice, &readbackDesc, null, &readback));
                _ring[slot] = readback;
            }
        }
    }

    private void ReleaseReductionResources()
    {
        for (int slot = 0; slot < RingSize; slot++) ReleaseAndClear(ref _ring[slot]);
        ReleaseAndClear(ref _reduceOutputUav);
        ReleaseAndClear(ref _reduceOutput);
        ReleaseAndClear(ref _reduceParams);
        ReleaseAndClear(ref _reduceShader);
    }

    private static void ReleaseAndClear(ref nint pointer)
    {
        if (pointer == 0) return;
        Marshal.Release(pointer);
        pointer = 0;
    }

    private enum ReduceOutcome { Sampled, Failed, Unsupported }

    private ReduceOutcome ProcessReduced(CapturedFrame frame, nint capturedTex)
    {
        unsafe
        {
            var deviceVtbl = *(nint**)_d3dDevice;
            var ctxVtbl = *(nint**)_d3dContext;

            var createSrv = (delegate* unmanaged<nint, nint, void*, nint*, int>)
                deviceVtbl[ScreenCaptureInterop.D3D11Vtbl.Device_CreateShaderResourceView];
            nint srv;
            int srvHr = createSrv(_d3dDevice, capturedTex, null, &srv);
            if (srvHr != 0)
            {
                if (srvHr == ScreenCaptureInterop.DXGI_ERROR_DEVICE_REMOVED
                    || srvHr == ScreenCaptureInterop.DXGI_ERROR_DEVICE_HUNG)
                {
                    Volatile.Write(ref _lastFailure, new FrameFailure("sampler_srv", srvHr, "", ""));
                    return ReduceOutcome.Failed;
                }

                LogPathFallback(srvHr, "desktop_texture_not_shader_readable");
                return ReduceOutcome.Unsupported;
            }

            try
            {
                nint shader = _reduceShader;
                nint paramsBuffer = _reduceParams;
                nint uav = _reduceOutputUav;
                uint keepCounts = uint.MaxValue;

                var setShader = (delegate* unmanaged<nint, nint, nint*, uint, void>)
                    ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_CSSetShader];
                var setConstants = (delegate* unmanaged<nint, uint, uint, nint*, void>)
                    ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_CSSetConstantBuffers];
                var setResources = (delegate* unmanaged<nint, uint, uint, nint*, void>)
                    ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_CSSetShaderResources];
                var setUavs = (delegate* unmanaged<nint, uint, uint, nint*, uint*, void>)
                    ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_CSSetUnorderedAccessViews];
                var dispatch = (delegate* unmanaged<nint, uint, uint, uint, void>)
                    ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_Dispatch];

                setShader(_d3dContext, shader, null, 0);
                setConstants(_d3dContext, 0, 1, &paramsBuffer);
                setResources(_d3dContext, 0, 1, &srv);
                setUavs(_d3dContext, 0, 1, &uav, &keepCounts);
                dispatch(_d3dContext, (uint)_gridCols, (uint)_gridRows, 1);

                nint none = 0;
                setUavs(_d3dContext, 0, 1, &none, &keepCounts);
                setResources(_d3dContext, 0, 1, &none);
                setConstants(_d3dContext, 0, 1, &none);
                setShader(_d3dContext, 0, null, 0);
            }
            finally
            {
                Marshal.Release(srv);
            }

            var copyResource = (delegate* unmanaged<nint, nint, nint, void>)
                ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_CopyResource];
            int slot = _ringHead;
            _ringHead = (slot + 1) % RingSize;
            copyResource(_d3dContext, _ring[slot], _reduceOutput);
            _ringTicks[slot] = frame.TimestampTicks;
            _ringSequence[slot] = ++_submitted;
            _ringPending[slot] = true;
            Volatile.Write(ref _hasPending, 1);

            return DrainRing(wait: _latestSample is null);
        }
    }

    private unsafe ReduceOutcome DrainRing(bool wait)
    {
        var ctxVtbl = *(nint**)_d3dContext;
        var map = (delegate* unmanaged<nint, nint, uint, uint, uint, ScreenCaptureInterop.D3D11_MAPPED_SUBRESOURCE*, int>)
            ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_Map];

        long below = long.MaxValue;
        bool newest = true;
        while (true)
        {
            int slot = -1;
            for (int i = 0; i < RingSize; i++)
            {
                if (_ringPending[i] && _ringSequence[i] < below
                    && (slot < 0 || _ringSequence[i] > _ringSequence[slot])) slot = i;
            }
            if (slot < 0)
            {
                Volatile.Write(ref _hasPending, AnyPending() ? 1 : 0);
                return ReduceOutcome.Sampled;
            }

            uint flags = wait && newest ? 0 : ScreenCaptureInterop.D3D11_MAP_FLAG_DO_NOT_WAIT;
            ScreenCaptureInterop.D3D11_MAPPED_SUBRESOURCE mapped;
            int hr = map(_d3dContext, _ring[slot], 0, ScreenCaptureInterop.D3D11_MAP_READ, flags, &mapped);
            if (hr == ScreenCaptureInterop.DXGI_ERROR_WAS_STILL_DRAWING)
            {
                below = _ringSequence[slot];
                newest = false;
                continue;
            }
            if (hr != 0)
            {
                _ringPending[slot] = false;
                Volatile.Write(ref _hasPending, AnyPending() ? 1 : 0);
                Volatile.Write(ref _lastFailure, new FrameFailure("sampler_map", hr, "", ""));
                DeckleVisionSource.Log.SamplerMapFailedDetail(hr);
                return ReduceOutcome.Failed;
            }

            try
            {
                mapped.RowPitch = (uint)(_gridCols * BytesPerCell);
                PublishMapped(_ringTicks[slot], in mapped);
            }
            finally
            {
                var unmap = (delegate* unmanaged<nint, nint, uint, void>)
                    ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_Unmap];
                unmap(_d3dContext, _ring[slot], 0);
            }

            long published = _ringSequence[slot];
            for (int i = 0; i < RingSize; i++)
            {
                if (_ringSequence[i] <= published) _ringPending[i] = false;
            }
            Volatile.Write(ref _hasPending, AnyPending() ? 1 : 0);
            return ReduceOutcome.Sampled;
        }
    }

    private bool AnyPending()
    {
        for (int i = 0; i < RingSize; i++) if (_ringPending[i]) return true;
        return false;
    }

    // DXGI delivers no frame until the screen changes, so finish a deferred frame on FrameWaitTimedOut or it is stranded.
    public void CompletePending()
    {
        if (Volatile.Read(ref _hasPending) == 0) return;
        lock (_lock)
        {
            if (_disposed || _path != FrameSamplerPath.GpuReduction) return;
            try
            {
                DrainRing(wait: false);
            }
            catch (Exception ex)
            {
                Volatile.Write(ref _lastFailure, new FrameFailure(
                    "sampler_process", ex.HResult, ExceptionTypeName.Of(ex), ex.Message));
            }
        }
    }

    private void PublishMapped(long timestampTicks, in ScreenCaptureInterop.D3D11_MAPPED_SUBRESOURCE mapped)
    {
        double elapsedSeconds = _lastProcessedTicks == 0
            ? 0
            : (timestampTicks - _lastProcessedTicks) / (double)System.Diagnostics.Stopwatch.Frequency;
        _lastProcessedTicks = timestampTicks;

        var sample = ReadSampleFromMapped(in mapped, elapsedSeconds);
        Volatile.Write(ref _latestSample, sample);
    }

    private static int _lastLoggedPath = -1;

    private void LogPathSelected()
    {
        int path = (int)_path;
        if (Interlocked.Exchange(ref _lastLoggedPath, path) == path) return;

        DeckleVisionSource.Log.SamplerPathSelected(
            _path == FrameSamplerPath.GpuReduction ? "gpu_reduction" : "legacy_mip_chain",
            Environment.GetEnvironmentVariable(PathVariable) is { Length: > 0 }
                ? "environment"
                : "default");
    }

    private void LogPathFallback(int hr, string reason)
        => DeckleVisionSource.Log.SamplerPathFallback("gpu_reduction", "legacy_mip_chain", hr, reason);
}