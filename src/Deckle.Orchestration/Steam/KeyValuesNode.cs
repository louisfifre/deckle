namespace Deckle.Orchestration;

public sealed class KeyValuesNode
{
    public KeyValuesNode(string key, string? value = null)
    {
        Key = key;
        Value = value;
    }

    public string Key { get; }

    public string? Value { get; }

    public List<KeyValuesNode> Children { get; } = new();

    public KeyValuesNode? this[string key] =>
        Children.Find(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase));

    public string? GetValue(string key) => this[key]?.Value;
}
