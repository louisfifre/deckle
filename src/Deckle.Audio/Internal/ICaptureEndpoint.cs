namespace Deckle.Audio.Internal;

internal readonly record struct CaptureDeviceIdentity(string EndpointId, string Name, bool IsDefault)
{
    public const string UnknownName = "unknown";

    public static CaptureDeviceIdentity Unresolved(string requestedEndpointId)
        => new(requestedEndpointId, UnknownName, string.IsNullOrEmpty(requestedEndpointId));
}

internal readonly record struct CaptureEndpointInfo(
    CaptureDeviceIdentity Device,
    CaptureMode Mode,
    bool Exclusive,
    CaptureFormat Format,
    double InputLatencyMs);

internal interface ICaptureEndpoint : IDisposable
{
    CaptureEndpointInfo Info { get; }

    int Start();
    int Stop();

    int Available();

    int Read(Span<float> interleaved, int frames);
}

internal sealed record CaptureOpenResult(
    ICaptureEndpoint? Endpoint,
    string? FailedStage,
    int ErrorCode,
    CaptureDeviceIdentity Device,
    IReadOnlyList<CaptureModeFallback> Fallbacks)
{
    public static CaptureOpenResult Opened(ICaptureEndpoint endpoint, IReadOnlyList<CaptureModeFallback> fallbacks)
        => new(endpoint, null, 0, endpoint.Info.Device, fallbacks);

    public static CaptureOpenResult Failed(string stage, int errorCode, CaptureDeviceIdentity device, IReadOnlyList<CaptureModeFallback> fallbacks)
        => new(null, stage, errorCode, device, fallbacks);
}

internal readonly record struct CaptureModeFallback(string Reason, int ErrorCode);

internal readonly record struct CaptureOptions(bool Exclusive);

internal interface ICaptureEndpointProvider
{
    CaptureOpenResult Open(string endpointId, CaptureOptions options);
}
