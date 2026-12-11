namespace Deckle.Security;

public sealed class SecretVaultException : Exception
{
    public SecretVaultException(string message) : base(message) { }
    public SecretVaultException(string message, Exception innerException)
        : base(message, innerException) { }
}
