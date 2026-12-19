using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Deckle.Diagnostics;

namespace Deckle.Vision;

// Windows.Graphics.Capture draws a yellow border that only the MSIX capability graphicsCaptureWithoutBorder removes.
public sealed partial class ScreenCaptureService : IDisposable
{
    public const int DefaultTargetFrameRateHz = 60;

    private readonly int _targetFrameRateHz;

    private const uint AcquireTimeoutMs = 20;

    private const int ErrorBackoffMs = 500;

    private const int AcquireFailureIncidentThreshold = 4;

    private const int AdmissionRefreshMs = 1_000;

    private const int MaxInvalidCallRecoveryAttempts = 10;

    private const int RecreateInitialBackoffMs = 2_000;
    private const int RecreateExtendedBackoffMs = 5_000;
    private const int MaxUnexpectedRecreateAttempts = 5;

    private const int HeartbeatIntervalMs = 5_000;

    private static readonly uint[] HdrFormats = new[]
    {
        ScreenCaptureInterop.DXGI_FORMAT_R16G16B16A16_FLOAT,
        ScreenCaptureInterop.DXGI_FORMAT_B8G8R8A8_UNORM,
    };
    private static readonly uint[] SdrFormats = new[]
    {
        ScreenCaptureInterop.DXGI_FORMAT_B8G8R8A8_UNORM,
        ScreenCaptureInterop.DXGI_FORMAT_R16G16B16A16_FLOAT,
    };

    private readonly object _lock = new();

    private IDirect3DDevice? _device;

    private nint _d3dDevicePtr;
    private nint _adapterPtr;
    private nint _output5Ptr;
    private nint _duplicationPtr;

    private Windows.Graphics.SizeInt32 _lastSize;
    private nint _hmon;
    private bool _disposed;

    private DirectXPixelFormat _activeFormat = DirectXPixelFormat.B8G8R8A8UIntNormalized;
    private uint _activeDxgiFormat = ScreenCaptureInterop.DXGI_FORMAT_B8G8R8A8_UNORM;
    private float _peakLuminance = 80f;
    private bool _isHdrSession;

    private CancellationTokenSource? _cts;
    private Task? _captureLoopTask;

    private long _frameCount;
    private long _startTimestamp;

    private bool _sessionStarted;

    private volatile string? _loopExitReason;

    private FrameFailure? _lastFrameFailure;

    private long _duplicationAcquiredTicks;

    public ScreenCaptureService(int targetFrameRateHz = DefaultTargetFrameRateHz)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetFrameRateHz);
        _targetFrameRateHz = targetFrameRateHz;
    }

    public int TargetFrameRateHz => _targetFrameRateHz;

    public bool IsRunning { get; private set; }

    public long FrameCount => Interlocked.Read(ref _frameCount);

    public FrameFailure? LastFrameFailure => Volatile.Read(ref _lastFrameFailure);

    public IDirect3DDevice? Device => _device;

    public DirectXPixelFormat ActiveFormat => _activeFormat;

    public bool IsHdrSession => _isHdrSession;

    public float PeakLuminance => _peakLuminance;

    public Windows.Graphics.SizeInt32 ContentSize => _lastSize;

    public event Action<CapturedFrame>? FrameArrived;

    public event Action? FrameWaitTimedOut;

    public event Action? FrameProcessingFailed;

    public event Action<string>? Stopped;

    public event Action? FormatChanged;

    public static bool IsSupported() => true;

    public static IReadOnlyList<CaptureMonitor> GetAvailableMonitors()
        => ScreenCaptureInterop.EnumerateMonitors()
            .Select(static monitor => new CaptureMonitor(
                monitor.DeviceName,
                monitor.IsPrimary,
                monitor.Width,
                monitor.Height))
            .ToArray();


}
