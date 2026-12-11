namespace Deckle.Anytype;

internal enum BackendEndpointVerdict
{
    Trusted,
    NotListening,
    Untrusted,
}

internal interface IBackendEndpointTrust
{
    BackendEndpointVerdict Inspect();
}

internal sealed class BackendEndpointTrust(
    IBackendProviderCatalog provider,
    IBackendProcessHost processes,
    IBackendListenerOwner listener) : IBackendEndpointTrust
{
    internal static BackendEndpointTrust CreateDefault(Uri endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!endpoint.IsLoopback || endpoint.Scheme != Uri.UriSchemeHttp)
            throw new InvalidOperationException(
                "A supervised Anytype endpoint must be a local HTTP listener.");

        return new(
            BackendInstallation.ProviderCatalog,
            new BackendProcessHost(),
            new BackendListenerOwner(endpoint.Port));
    }

    public BackendEndpointVerdict Inspect()
    {
        BackendListenerSnapshot snapshot = listener.Inspect();

        if (snapshot.State == BackendListenerState.Unbound)
            return BackendEndpointVerdict.NotListening;
        if (snapshot.State != BackendListenerState.Owned)
            return BackendEndpointVerdict.Untrusted;

        using IBackendProcess? owner = processes.Open(snapshot.ProcessId);
        if (owner is null || owner.HasExited)
            return BackendEndpointVerdict.Untrusted;

        try
        {
            string actual = Path.GetFullPath(owner.ExecutablePath);
            return provider.TrustedExecutablePaths().Any(path =>
                string.Equals(Path.GetFullPath(path), actual, StringComparison.OrdinalIgnoreCase))
                ? BackendEndpointVerdict.Trusted
                : BackendEndpointVerdict.Untrusted;
        }
        catch (Exception ex) when (ex is
            ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            return BackendEndpointVerdict.Untrusted;
        }
    }
}
