namespace Deckle.Folders;

public abstract record Destination;

public sealed record HomeDestination : Destination
{
    public static HomeDestination Instance { get; } = new();
}

public sealed record FolderDestination(FolderPlace Place) : Destination;
