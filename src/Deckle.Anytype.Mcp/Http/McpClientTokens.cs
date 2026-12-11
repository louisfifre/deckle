using System.Security.Cryptography;
using System.Text;
using Deckle.Security;

namespace Deckle.Anytype.Mcp;

public sealed class McpClientTokens
{
    private readonly ISecretVault _vault;
    private readonly IReadOnlyList<McpClientProfile> _clients;

    public McpClientTokens(
        ISecretVault vault,
        IReadOnlyList<McpClientProfile>? clients = null)
    {
        ArgumentNullException.ThrowIfNull(vault);
        _vault = vault;
        _clients = clients?.ToArray() ?? McpClients.All;

        RequireUnique(_clients.Select(client => client.Id), "client id");
        RequireUnique(_clients.Select(client => client.TokenSecretName), "token secret name");
        RequireUnique(_clients.Select(client => client.TokenEnvVar), "token environment variable");
    }

    private volatile IReadOnlyList<(McpClientProfile Client, byte[] Token)>? _snapshot;

    public void EnsureMinted()
    {
        int minted = 0;
        foreach (var client in _clients)
        {
            if (!_vault.TryGet(client.TokenSecretName, out string? existing) || string.IsNullOrWhiteSpace(existing))
            {
                _vault.Set(client.TokenSecretName, Mint());
                minted++;
            }
        }

        _snapshot = null;
        DeckleAnytypeMcpSource.Log.TokensMinted(_clients.Count, minted);
    }

    // SetEnvironmentVariable at User scope broadcasts WM_SETTINGCHANGE to every top-level window, so skip unchanged values.
    public void MaterializeEnvironmentVariables()
    {
        int published = 0, unchanged = 0, missing = 0;
        foreach (var client in _clients)
        {
            if (!_vault.TryGet(client.TokenSecretName, out string? token) || token is null)
            {
                missing++;
                continue;
            }

            string? current = Environment.GetEnvironmentVariable(
                client.TokenEnvVar, EnvironmentVariableTarget.User);
            if (current == token)
            {
                unchanged++;
                continue;
            }

            Environment.SetEnvironmentVariable(
                client.TokenEnvVar, token, EnvironmentVariableTarget.User);
            published++;
        }

        DeckleAnytypeMcpSource.Log.TokenVariablesPublished(_clients.Count, published, unchanged, missing);
        if (missing > 0)
            DeckleAnytypeMcpSource.Log.TokenVariablesMissing(_clients.Count, missing);
    }

    public McpClientProfile? Authenticate(string? bearer)
    {
        if (string.IsNullOrEmpty(bearer))
            return null;

        var snapshot = _snapshot ??= LoadSnapshot();

        byte[] presented = Encoding.UTF8.GetBytes(bearer);
        foreach (var (client, expected) in snapshot)
        {
            if (presented.Length == expected.Length &&
                CryptographicOperations.FixedTimeEquals(presented, expected))
            {
                return client;
            }
        }

        return null;
    }

    private IReadOnlyList<(McpClientProfile Client, byte[] Token)> LoadSnapshot()
    {
        var entries = new List<(McpClientProfile, byte[])>(_clients.Count);
        foreach (var client in _clients)
        {
            if (_vault.TryGet(client.TokenSecretName, out string? token) && !string.IsNullOrWhiteSpace(token))
                entries.Add((client, Encoding.UTF8.GetBytes(token)));
        }
        return entries;
    }

    private static void RequireUnique(IEnumerable<string> values, string label)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string value in values)
            if (!seen.Add(value))
                throw new ArgumentException($"Duplicate MCP {label}: {value}.", nameof(values));
    }

    private static string Mint()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
