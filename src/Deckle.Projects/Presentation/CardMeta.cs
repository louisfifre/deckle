namespace Deckle.Projects;

public static class CardMeta
{
    public const string NoVersionYet = "No version yet";
    public const string FolderNotFound = "This folder was not found";

    public static string Text(ProjectReading? reading)
    {
        if (reading is null) return "";
        if (reading.Folder == FolderState.Missing) return FolderNotFound;

        List<string> parts = [reading.Version.Tag ?? NoVersionYet];
        if (reading.Version.ShowsCount) parts.Add($"{reading.Version.Count} versions found");
        if (reading.UncommittedFiles is > 0) parts.Add($"{reading.UncommittedFiles} uncommitted");
        return string.Join(" · ", parts);
    }
}
