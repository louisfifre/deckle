using System.Text.Json.Serialization;

namespace Deckle.Orchestration;

public sealed class AppRules : IJsonOnDeserialized
{
    public Dictionary<string, HdrRule> HdrByMonitor { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public void OnDeserialized() =>
        HdrByMonitor = new Dictionary<string, HdrRule>(HdrByMonitor, StringComparer.OrdinalIgnoreCase);

    internal AppRules Clone() => new()
    {
        HdrByMonitor = new Dictionary<string, HdrRule>(HdrByMonitor, StringComparer.OrdinalIgnoreCase),
    };
}
