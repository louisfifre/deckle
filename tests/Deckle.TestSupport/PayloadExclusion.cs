namespace Deckle.TestSupport;

public static class PayloadExclusion
{
    public static readonly string[] ExcludedPayloadTokens =
    [
        "password", "passphrase", "secret", "token", "apikey", "credential", "credentials",
        "cookie", "authorization", "bearer", "ssid", "transcript", "utterance", "typed",
        "clipboard", "email", "phone", "username", "text",
    ];

    private static readonly string[] ExcludedNames = ["api_key", "user_name", "access_key"];

    public static string? Excluded(string parameterName)
    {
        string name = parameterName.ToLowerInvariant();
        string? whole = ExcludedNames.FirstOrDefault(n => n == name);
        return whole ?? name.Split('_').FirstOrDefault(t => ExcludedPayloadTokens.Contains(t));
    }
}
