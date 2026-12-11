namespace Deckle.Projects;

public abstract record ScriptMenuListing
{
    private ScriptMenuListing() { }

    public sealed record NoMenu : ScriptMenuListing;

    public sealed record NoShell : ScriptMenuListing;

    public sealed record Unreadable(string LastLines) : ScriptMenuListing;

    public sealed record Listed(IReadOnlyList<ScriptMenuEntry> Entries) : ScriptMenuListing;
}
