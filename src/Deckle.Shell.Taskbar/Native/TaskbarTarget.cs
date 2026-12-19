namespace Deckle.Shell.Taskbar;

internal sealed record TaskbarTarget(TaskbarTargetKind Kind, string ProcessName, bool Packaged)
{
    public static TaskbarTarget Explorer { get; } = new(TaskbarTargetKind.Explorer, "explorer", Packaged: false);

    public static TaskbarTarget StartMenu { get; } = new(TaskbarTargetKind.StartMenu, "StartMenuExperienceHost", Packaged: true);

    public string PipeName(int sessionId, string? instance = null)
    {
        string name = Kind == TaskbarTargetKind.Explorer
            ? $"Deckle.Taskbar.{sessionId}"
            : $"Deckle.Taskbar.{sessionId}.{ProcessName}";
        return string.IsNullOrEmpty(instance) ? name : $"{name}.{instance}";
    }
}

internal enum TaskbarTargetKind
{
    Explorer,
    StartMenu,
}
