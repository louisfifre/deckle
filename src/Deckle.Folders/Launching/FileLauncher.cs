namespace Deckle.Folders;

public enum LaunchStatus
{
    Launched,
    Missing,
    Failed,
}

public readonly record struct LaunchOutcome(LaunchStatus Status, int ErrorCode = 0);

public interface IFileLauncher
{
    LaunchOutcome Open(string path);

    LaunchOutcome ShowInFolder(string path);
}
