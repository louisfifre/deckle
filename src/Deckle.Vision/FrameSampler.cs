using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using Windows.Graphics;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.UI;
using Deckle.Composition;
using Deckle.Diagnostics;

namespace Deckle.Vision;

// A D3D11 immediate context takes one thread at a time; a Map from another thread raced AcquireNextFrame and crashed.
public sealed partial class FrameSampler : IAsyncDisposable
{
    private readonly int _sourceWidth;
    private readonly int _sourceHeight;

    private readonly int _targetMip;
    private readonly int _gridCols;
    private readonly int _gridRows;

    private readonly uint _dxgiFormat;
    private readonly bool _isHdr;
    private readonly float _peakLuminance;

    private readonly float _displayPeakScRgb;

    private float _contentPeak = 1.0f;

    internal static readonly double ContentPeakRetentionPerSecond = Math.Pow(0.97, 15);

    private long _lastProcessedTicks;

    internal static float ContentPeakRetention(double elapsedSeconds)
        => elapsedSeconds <= 0
            ? 1f
            : (float)Math.Pow(ContentPeakRetentionPerSecond, elapsedSeconds);

    private double _exposureEv = 0.0;

    private FrameSamplerPath _path;

    private nint _d3dDevice;
    private nint _d3dContext;
    private nint _intermediateTex;
    private nint _intermediateSrv;
    private nint _stagingTex;

    private SampledFrame? _latestSample;
    private readonly object _lock = new();
    private bool _disposed;

    private long _intermediateTexAcquiredTicks;
    private long _stagingTexAcquiredTicks;

    private FrameFailure? _lastFailure;

    public SampledFrame? LatestSample => Volatile.Read(ref _latestSample);

    public FrameFailure? LastFailure => Volatile.Read(ref _lastFailure);

    public int GridCols => _gridCols;
    public int GridRows => _gridRows;
    public bool IsHdr   => _isHdr;

    public float ContentPeak => _contentPeak;

    public void SetExposureEv(double exposureEv) => _exposureEv = exposureEv;

    public FrameSampler(
        IDirect3DDevice device,
        SizeInt32 sourceSize,
        DirectXPixelFormat poolFormat,
        float peakLuminance)
        : this(device, sourceSize, poolFormat, peakLuminance, DefaultPath)
    {
    }

    internal FrameSampler(
        IDirect3DDevice device,
        SizeInt32 sourceSize,
        DirectXPixelFormat poolFormat,
        float peakLuminance,
        FrameSamplerPath path)
    {
        _path = path;
        _sourceWidth  = sourceSize.Width;
        _sourceHeight = sourceSize.Height;
        _peakLuminance = peakLuminance > 0 ? peakLuminance : 80f;

        _isHdr = poolFormat == DirectXPixelFormat.R16G16B16A16Float;
        _dxgiFormat = _isHdr
            ? ScreenCaptureInterop.DXGI_FORMAT_R16G16B16A16_FLOAT
            : ScreenCaptureInterop.DXGI_FORMAT_B8G8R8A8_UNORM;

        _displayPeakScRgb = _isHdr ? MathF.Max(_peakLuminance / 80f, 1f) : 1f;

        (_targetMip, _gridCols, _gridRows) =
            ComputeTargetMip(_sourceWidth, _sourceHeight, TargetCols, TargetRows);

        _d3dDevice = ScreenCaptureInterop.GetD3D11Device(device);

        unsafe
        {
            var deviceVtbl = *(nint**)_d3dDevice;
            var getImmediateContext = (delegate* unmanaged<nint, nint*, void>)
                deviceVtbl[ScreenCaptureInterop.D3D11Vtbl.Device_GetImmediateContext];
            nint ctxPtr;
            getImmediateContext(_d3dDevice, &ctxPtr);
            _d3dContext = ctxPtr;
        }

        if (_path == FrameSamplerPath.GpuReduction)
        {
            try
            {
                CreateReductionResources();
            }
            catch (Exception ex)
            {
                ReleaseReductionResources();
                _path = FrameSamplerPath.Legacy;
                LogPathFallback(ex.HResult, ExceptionTypeName.Of(ex));
            }
        }

        if (_path == FrameSamplerPath.Legacy) CreateLegacyResources();
        LogPathSelected();

        DeckleVisionSource.Log.SamplerInitialized(
            _gridCols, _gridRows, _targetMip,
            _isHdr ? "scrgb_to_srgb" : "none", _peakLuminance);
    }

    private const int TargetCols = 30;
    private const int TargetRows = 17;

    public static (int Cols, int Rows) GridFor(int sourceWidth, int sourceHeight)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0) return (0, 0);
        var (_, cols, rows) = ComputeTargetMip(sourceWidth, sourceHeight, TargetCols, TargetRows);
        return (cols, rows);
    }

    private static (int mip, int cols, int rows) ComputeTargetMip(
        int width, int height, int targetCols, int targetRows)
    {
        int mip = 0;
        int w = width, h = height;
        while (w / 2 >= targetCols && h / 2 >= targetRows)
        {
            w /= 2;
            h /= 2;
            mip++;
        }
        return (mip, w, h);
    }


}
