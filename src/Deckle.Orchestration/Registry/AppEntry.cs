namespace Deckle.Orchestration;

public sealed class AppEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string DisplayName { get; set; } = string.Empty;

    public AppKind Kind { get; set; } = AppKind.App;

    public AppSource Source { get; set; } = AppSource.Manual;

    public string? ExecutablePath { get; set; }

    public string? InstallDirectory { get; set; }

    public string ProcessName { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public string? SteamAppId { get; set; }

    public AppRules Rules { get; set; } = new();

    internal AppEntry Clone() => new()
    {
        Id = Id,
        DisplayName = DisplayName,
        Kind = Kind,
        Source = Source,
        ExecutablePath = ExecutablePath,
        InstallDirectory = InstallDirectory,
        ProcessName = ProcessName,
        Enabled = Enabled,
        SteamAppId = SteamAppId,
        Rules = Rules.Clone(),
    };
}
