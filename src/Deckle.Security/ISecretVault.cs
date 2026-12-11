namespace Deckle.Security;

public interface ISecretVault
{
    bool TryGet(string name, out string? value);

    bool Contains(string name);

    void Set(string name, string value);

    bool Remove(string name);
}
