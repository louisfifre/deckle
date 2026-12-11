using System.Security.Cryptography;
using System.Text;

namespace Deckle.Anytype;

public static class GatewayKeyFingerprint
{
    private const int Bytes = 8;

    public static string Of(AnytypeCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentException.ThrowIfNullOrEmpty(credentials.ApiKey);
        return Of(string.Join('\n',
            credentials.ApiKey, credentials.SpaceId, credentials.ApiUrl, credentials.ApiVersion));
    }

    public static string Of(string apiKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(apiKey);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(apiKey));
        return Convert.ToHexStringLower(hash.AsSpan(0, Bytes));
    }
}