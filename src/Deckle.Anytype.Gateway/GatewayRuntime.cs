using Deckle.Anytype.Mcp;
using Deckle.Diagnostics;
using Deckle.Home;
using Deckle.Security;

namespace Deckle.Anytype.Gateway;

internal static class GatewayRuntime
{
    private static readonly TimeSpan DrainBudget = TimeSpan.FromSeconds(5);

    private static IReadOnlyList<McpClientProfile> ClientsFor(AnytypeApiClient api)
    {
        try
        {
            return HomeMcp.IsConnected(AnytypeSpaceAliases.Load(api.SpaceId))
                ? [.. McpClients.All, HomeMcp.Client]
                : [.. McpClients.All];
        }
        catch (InvalidOperationException)
        {
            return [.. McpClients.All];
        }
    }

    public static (int ExitCode, string Outcome) Run()
    {
        AnytypeApiClient api;
        string keyFingerprint;
        try
        {
            AnytypeCredentials credentials = AnytypeCredentials.Load();
            keyFingerprint = GatewayKeyFingerprint.Of(credentials);
            api = AnytypeApiClient.CreateForResidentGateway(credentials);
        }
        catch (Exception ex) when (ex is InvalidOperationException or SecretVaultException or UriFormatException)
        {
            string reason = ex switch
            {
                SecretVaultException => "vault_error",
                UriFormatException   => "bad_endpoint",
                _                    => "credentials_missing",
            };
            DeckleAnytypeMcpSource.Log.HostProvisioningFailed(reason, ExceptionTypeName.Of(ex), ex.Message);
            return (GatewayContract.ExitCodes.NotProvisioned, "not_provisioned");
        }

        McpHttpHost? host = null;
        bool drained = true;
        try
        {
            IReadOnlyList<McpClientProfile> clients = ClientsFor(api);
            var tokens = new McpClientTokens(SecretVault.CreateDefault(), clients);
            try
            {
                tokens.EnsureMinted();
                tokens.MaterializeEnvironmentVariables();
            }
            catch (SecretVaultException ex)
            {
                DeckleAnytypeMcpSource.Log.HostProvisioningFailed("token_mint_failed", ExceptionTypeName.Of(ex), ex.Message);
                return (GatewayContract.ExitCodes.NotProvisioned, "not_provisioned");
            }

            DeletionApproval.Current = new PipeDeletionApproval(GatewayContract.DeletionApprovalPipeName);

            using var stop = new EventWaitHandle(false, EventResetMode.ManualReset,
                GatewayContract.StopEventName(Environment.ProcessId));
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                try { stop.Set(); }
                catch (ObjectDisposedException) { }
            };

            host = new McpHttpHost(api, tokens, keyFingerprint: keyFingerprint);
            if (!host.Start())
                return (GatewayContract.ExitCodes.ListenFailed, "listen_failed");

            stop.WaitOne();

            using var drain = new CancellationTokenSource(DrainBudget);
            drained = host.StopAsync(drain.Token).GetAwaiter().GetResult();
            return (GatewayContract.ExitCodes.Stopped, "stopped");
        }
        finally
        {
            if (drained)
            {
                host?.DisposeAsync().AsTask().GetAwaiter().GetResult();
                api.Dispose();
            }
        }
    }
}
