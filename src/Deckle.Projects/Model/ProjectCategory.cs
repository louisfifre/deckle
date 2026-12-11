namespace Deckle.Projects;

public sealed record ProjectCategory(string Id, string Name)
{
    public const string DefaultName = "New category";
}
