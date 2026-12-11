namespace Deckle.Lighting;

public interface ILightOutput : IAsyncDisposable
{
    bool IsConnected { get; }

    bool RequiresContinuousColorUpdates => false;

    int? PreferredColorUpdateRateHz => null;

    Task ConnectAsync(CancellationToken ct = default);

    Task SetColorAsync(LightColor color, CancellationToken ct = default);
}

public interface IMultiLightOutput : ILightOutput
{
    Task<IReadOnlyList<LightDescriptor>> ListLightsAsync(CancellationToken ct = default);

    Task SetLightColorsAsync(IReadOnlyDictionary<string, LightColor> colorsByLightId, CancellationToken ct = default);

    Task IdentifyLightAsync(string lightId, CancellationToken ct = default);

    Task StopIdentifyAsync(string lightId, CancellationToken ct = default);
}
