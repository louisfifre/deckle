namespace Deckle.Projects.Views;

internal static class ProjectStoreExtensions
{
    public static bool HoldsNothing(this ProjectStore store) =>
        store.Projects.Count == 0 && store.Categories.Count == 0;
}
