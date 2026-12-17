using Deckle.Diagnostics;
using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

public sealed class HuePairingService : IDisposable
{
    internal const string ManualBridgeId = "manual";

    private static readonly Lazy<HuePairingService> _instance =
        new(() => new HuePairingService());
    public static HuePairingService Instance => _instance.Value;

    private readonly object _gate = new();
    private readonly SemaphoreSlim _availabilityGate = new(1, 1);
    private HueBridgeClient? _bridgeClient;
    private HueBridge?       _pairedBridge;
    private bool _disposed;

    public static TimeSpan DefaultPairingTimeout => TimeSpan.FromSeconds(30);
    public static TimeSpan DefaultPollInterval   => TimeSpan.FromSeconds(2);

    private HuePairingService()
    {
        try
        {
            RestoreFromSettings();
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.BridgeAutoRestoreFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    public HueBridgeClient? Bridge
    {
        get { lock (_gate) { return _bridgeClient; } }
    }

    public HueBridge? PairedBridge
    {
        get { lock (_gate) { return _pairedBridge; } }
    }

    public bool IsPaired
    {
        get { lock (_gate) { return _bridgeClient is { IsPaired: true }; } }
    }

    public event Action? BridgeChanged;

    public Task<IReadOnlyList<HueBridge>> DiscoverAsync(CancellationToken ct = default)
        => HueDiscovery.DiscoverLocalAsync(ct);

    public Task<IReadOnlyList<HueBridge>> DiscoverViaCloudAsync(CancellationToken ct = default)
        => HueDiscovery.DiscoverViaCloudAsync(ct);

    public async Task<HueCredentials> PairAsync(
        HueBridge bridge,
        TimeSpan? timeout = null,
        TimeSpan? pollInterval = null,
        CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var effectiveTimeout = timeout ?? DefaultPairingTimeout;
        var effectivePoll    = pollInterval ?? DefaultPollInterval;
        bridge = await CanonicalizeManualBridgeAsync(bridge, ct).ConfigureAwait(false);

        var candidate = new HueBridgeClient(bridge);
        HueCredentials creds;
        try
        {
            creds = await candidate.PairAsync(effectiveTimeout, effectivePoll, ct)
                                    .ConfigureAwait(false);
        }
        catch
        {
            candidate.Dispose();
            throw;
        }

        CommitPairing(candidate, bridge, creds);

        DeckleAmbientSource.Log.BridgePairingStored();
        DeckleAmbientSource.Log.BridgePairingStoredDetail(bridge.Id);

        BridgeChanged?.Invoke();
        return creds;
    }

    public void RestoreFromSettings()
    {
        HueBridge bridge;
        HueBridgeClient client;
        HueBridgeClient? previous;
        bool clientKeyPresent;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var settings = AmbientSettingsService.Instance.Current;
            if (string.IsNullOrWhiteSpace(settings.HueBridgeIp) ||
                string.IsNullOrWhiteSpace(settings.HueBridgeId) ||
                string.IsNullOrWhiteSpace(settings.HueUsername))
            {
                DeckleAmbientSource.Log.BridgeRestoreSkipped();
                return;
            }

            bridge = new HueBridge(settings.HueBridgeId!, settings.HueBridgeIp!, 443);
            var storedClientKey = HueClientKeyStore.TryGetClientKey(
                settings.HueBridgeId!, settings.HueUsername!);
            clientKeyPresent = !string.IsNullOrEmpty(storedClientKey);
            var creds = new HueCredentials(settings.HueUsername!, storedClientKey ?? "");
            client = new HueBridgeClient(bridge, creds);

            previous = _bridgeClient;
            _bridgeClient = client;
            _pairedBridge = bridge;
        }
        previous?.Dispose();

        DeckleAmbientSource.Log.BridgeRestoredFromSettings(clientKeyPresent);
        DeckleAmbientSource.Log.BridgeRestoredFromSettingsDetail(bridge.Id, bridge.InternalIpAddress);

        BridgeChanged?.Invoke();
    }

    public async Task<HueBridgeClient> GetAvailableBridgeAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _availabilityGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            HueBridgeClient current;
            HueBridge cachedBridge;
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                current = GetRequiredBridgeUnsafe();
                cachedBridge = _pairedBridge
                    ?? throw new InvalidOperationException("Paired bridge identity is unavailable.");
            }
            var credentials = current.Credentials!;

            string actualBridgeId;
            try
            {
                actualBridgeId = await current.GetBridgeIdAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return await RecoverEndpointAsync(current, cachedBridge, credentials, "probe_failed", ex, ct)
                    .ConfigureAwait(false);
            }

            if (!IsManualBridgeId(cachedBridge.Id))
            {
                if (string.Equals(cachedBridge.Id, actualBridgeId, StringComparison.OrdinalIgnoreCase))
                    return GetCurrentAfterProbe(current);

                return await RecoverEndpointAsync(
                    current,
                    cachedBridge,
                    credentials,
                    "identity_mismatch",
                    new InvalidDataException(
                        $"Cached Hue endpoint identifies as '{actualBridgeId}', expected '{cachedBridge.Id}'."),
                    ct).ConfigureAwait(false);
            }

            try
            {
                await current.ListGroupsAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return await RecoverEndpointAsync(current, cachedBridge, credentials, "probe_failed", ex, ct)
                    .ConfigureAwait(false);
            }

            return ActivateRecoveredEndpoint(
                current,
                cachedBridge with { Id = actualBridgeId },
                cachedBridge,
                credentials);
        }
        finally
        {
            _availabilityGate.Release();
        }
    }

    public async Task<HueBridgeClient> RelocateBridgeAsync(Exception cause, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(cause);
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _availabilityGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            HueBridgeClient current;
            HueBridge cachedBridge;
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                current = GetRequiredBridgeUnsafe();
                cachedBridge = _pairedBridge
                    ?? throw new InvalidOperationException("Paired bridge identity is unavailable.");
            }

            return await RecoverEndpointAsync(
                current, cachedBridge, current.Credentials!, "no_answer", cause, ct)
                .ConfigureAwait(false);
        }
        finally
        {
            _availabilityGate.Release();
        }
    }

    public Task<IReadOnlyList<HueGroup>> ListGroupsAsync(CancellationToken ct = default)
        => GetRequiredBridge().ListGroupsAsync(ct);

    public Task<IReadOnlyList<HueLight>> ListLightsInGroupAsync(string groupId, CancellationToken ct = default)
        => GetRequiredBridge().ListLightsInGroupAsync(groupId, ct);

    public Task<IReadOnlyList<HueEntertainmentArea>> ListEntertainmentConfigurationsAsync(CancellationToken ct = default)
        => GetRequiredBridge().ListEntertainmentConfigurationsAsync(ct);

    public void Forget()
    {
        HueBridgeClient? previous;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var settings = AmbientSettingsService.Instance.Current;
            if (!string.IsNullOrWhiteSpace(settings.HueBridgeId) &&
                !string.IsNullOrWhiteSpace(settings.HueUsername))
            {
                HueClientKeyStore.RemoveClientKey(settings.HueBridgeId, settings.HueUsername);
            }
            settings.HueBridgeIp = null;
            settings.HueBridgeId = null;
            settings.HueUsername = null;
            settings.HueLastGroupId = null;
            AmbientSettingsService.Instance.Save();

            previous = _bridgeClient;
            _bridgeClient = null;
            _pairedBridge = null;
        }
        previous?.Dispose();

        DeckleAmbientSource.Log.BridgeForgotten();

        BridgeChanged?.Invoke();
    }

    private static bool IsManualBridgeId(string bridgeId)
        => string.Equals(bridgeId, ManualBridgeId, StringComparison.OrdinalIgnoreCase);

    private static async Task<HueBridge> CanonicalizeManualBridgeAsync(
        HueBridge bridge,
        CancellationToken ct)
    {
        if (!IsManualBridgeId(bridge.Id)) return bridge;

        using var client = new HueBridgeClient(bridge);
        string bridgeId = await client.GetBridgeIdAsync(ct).ConfigureAwait(false);
        return bridge with { Id = bridgeId };
    }

    private async Task<HueBridgeClient> RecoverEndpointAsync(
        HueBridgeClient expectedClient,
        HueBridge cachedBridge,
        HueCredentials credentials,
        string reason,
        Exception cause,
        CancellationToken ct)
    {
        DeckleAmbientSource.Log.BridgeEndpointRecoveryStarting(reason, ExceptionTypeName.Of(cause), cause.Message);

        var discovered = await HueDiscovery.DiscoverLocalAsync(ct).ConfigureAwait(false);
        var resolution = await HueEndpointResolver.FindAsync(
            cachedBridge.Id,
            discovered,
            (bridge, token) => ValidateCandidateAsync(bridge, credentials, token),
            ct).ConfigureAwait(false);

        if (resolution.Bridge is null)
        {
            string failureReason = resolution.Candidates == 0
                ? "not_found"
                : resolution.Valid > 1 ? "ambiguous" : "no_valid_candidate";
            DeckleAmbientSource.Log.BridgeEndpointRecoveryFailed(
                failureReason, ExceptionTypeName.Of(cause), cause.Message);
            DeckleAmbientSource.Log.BridgeEndpointRecoveryFailedDetail(
                cachedBridge.Id,
                cachedBridge.InternalIpAddress,
                resolution.Candidates,
                resolution.Valid,
                ExceptionTypeName.Of(cause));
            throw new HueBridgeUnreachableException(
                $"Hue bridge '{cachedBridge.Id}' could not be recovered after its cached endpoint failed.",
                cause);
        }

        return ActivateRecoveredEndpoint(
            expectedClient,
            resolution.Bridge,
            cachedBridge,
            credentials);
    }

    private static async Task<bool> ValidateCandidateAsync(
        HueBridge bridge,
        HueCredentials credentials,
        CancellationToken ct)
    {
        try
        {
            using var client = new HueBridgeClient(bridge, credentials);
            string actualBridgeId = await client.GetBridgeIdAsync(ct).ConfigureAwait(false);
            if (!string.Equals(actualBridgeId, bridge.Id, StringComparison.OrdinalIgnoreCase))
            {
                DeckleAmbientSource.Log.BridgeCandidateRejectedDetail(
                    bridge.InternalIpAddress, "identity_mismatch", "none", "none");
                return false;
            }

            await client.ListGroupsAsync(ct).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.BridgeCandidateRejectedDetail(
                bridge.InternalIpAddress, "exception", ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    private HueBridgeClient ActivateRecoveredEndpoint(
        HueBridgeClient expectedClient,
        HueBridge bridge,
        HueBridge previousBridge,
        HueCredentials credentials)
    {
        var next = new HueBridgeClient(bridge, credentials);
        bool identityMigrated = !string.Equals(
            previousBridge.Id,
            bridge.Id,
            StringComparison.OrdinalIgnoreCase);

        HueBridgeClient? current;
        bool activated = false;
        try
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                current = _bridgeClient;
                if (!ReferenceEquals(current, expectedClient))
                {
                }
                else
                {
                    if (identityMigrated && !string.IsNullOrWhiteSpace(credentials.ClientKey))
                    {
                        HueClientKeyStore.StoreClientKey(
                            bridge.Id,
                            credentials.Username,
                            credentials.ClientKey);
                    }

                    var settings = AmbientSettingsService.Instance.Current;
                    settings.HueBridgeId = bridge.Id;
                    settings.HueBridgeIp = bridge.InternalIpAddress;
                    AmbientSettingsService.Instance.Save();

                    if (identityMigrated)
                    {
                        HueClientKeyStore.RemoveClientKey(
                            previousBridge.Id,
                            credentials.Username);
                    }

                    _bridgeClient = next;
                    _pairedBridge = bridge;
                    activated = true;
                }
            }
        }
        catch
        {
            next.Dispose();
            throw;
        }

        if (!activated)
        {
            next.Dispose();
            return current is { IsPaired: true }
                ? current
                : throw new InvalidOperationException(
                    "Hue pairing changed while bridge endpoint recovery was running.");
        }

        expectedClient.Dispose();
        DeckleAmbientSource.Log.BridgeEndpointRecovered();
        DeckleAmbientSource.Log.BridgeEndpointRecoveredDetail(
            bridge.Id,
            previousBridge.InternalIpAddress,
            bridge.InternalIpAddress,
            identityMigrated);
        BridgeChanged?.Invoke();
        return next;
    }

    private void CommitPairing(
        HueBridgeClient client,
        HueBridge bridge,
        HueCredentials credentials)
    {
        HueBridgeClient? previous = null;
        try
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                var settings = AmbientSettingsService.Instance.Current;
                string? previousBridgeId = settings.HueBridgeId;
                string? previousUsername = settings.HueUsername;

                if (!string.IsNullOrWhiteSpace(credentials.ClientKey))
                {
                    HueClientKeyStore.StoreClientKey(
                        bridge.Id,
                        credentials.Username,
                        credentials.ClientKey);
                }

                settings.HueBridgeIp = bridge.InternalIpAddress;
                settings.HueBridgeId = bridge.Id;
                settings.HueUsername = credentials.Username;
                AmbientSettingsService.Instance.Save();

                if (!string.IsNullOrWhiteSpace(previousBridgeId) &&
                    !string.IsNullOrWhiteSpace(previousUsername) &&
                    (!string.Equals(previousBridgeId, bridge.Id, StringComparison.OrdinalIgnoreCase) ||
                     !string.Equals(previousUsername, credentials.Username, StringComparison.Ordinal)))
                {
                    HueClientKeyStore.RemoveClientKey(previousBridgeId, previousUsername);
                }

                previous = _bridgeClient;
                _bridgeClient = client;
                _pairedBridge = bridge;
            }
        }
        catch
        {
            client.Dispose();
            throw;
        }

        if (!ReferenceEquals(previous, client)) previous?.Dispose();
    }

    private HueBridgeClient GetRequiredBridge()
    {
        lock (_gate)
        {
            return GetRequiredBridgeUnsafe();
        }
    }

    private HueBridgeClient GetRequiredBridgeUnsafe()
    {
        var client = _bridgeClient;
        if (client is null || !client.IsPaired)
        {
            throw new InvalidOperationException(
                "No bridge is currently paired. Call PairAsync or RestoreFromSettings first.");
        }
        return client;
    }

    private HueBridgeClient GetCurrentAfterProbe(HueBridgeClient expectedClient)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return ReferenceEquals(_bridgeClient, expectedClient)
                ? expectedClient
                : GetRequiredBridgeUnsafe();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        HueBridgeClient? previous;
        lock (_gate)
        {
            previous       = _bridgeClient;
            _bridgeClient  = null;
            _pairedBridge  = null;
        }
        previous?.Dispose();
    }
}
