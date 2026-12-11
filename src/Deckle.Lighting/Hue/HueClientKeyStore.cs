namespace Deckle.Lighting;

public static class HueClientKeyStore
{
    public static void StoreClientKey(string bridgeId, string username, string clientKey)
        => HueCredentialVault.CreateDefault().StoreClientKey(bridgeId, username, clientKey);

    public static string? TryGetClientKey(string bridgeId, string username)
        => HueCredentialVault.CreateDefault().TryGetClientKey(bridgeId, username);

    public static bool RemoveClientKey(string bridgeId, string username)
        => HueCredentialVault.CreateDefault().RemoveClientKey(bridgeId, username);
}
