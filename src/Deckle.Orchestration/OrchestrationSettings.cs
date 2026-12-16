namespace Deckle.Orchestration;

public sealed class OrchestrationSettings
{
    public List<AppEntry> Entries { get; set; } = new();

    public List<string> ScanFolders { get; set; } = new();
}
