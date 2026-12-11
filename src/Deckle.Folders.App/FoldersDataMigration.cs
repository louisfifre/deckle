namespace Deckle.Folders.App;

public static class FoldersDataMigration
{
    public const string OldAppId = "atelier";
    public const string NewAppId = "folders";

    private const string ModulesFolderName = "modules";

    public static FoldersDataMigrationResult Run(string suiteRoot) => Run(suiteRoot, Directory.Move);

    public static FoldersDataMigrationResult Run(string suiteRoot, Action<string, string> move)
    {
        string oldRootName = Path.Combine(AppsFolderName, OldAppId);
        string newRootName = Path.Combine(AppsFolderName, NewAppId);
        string oldRoot = Path.Combine(suiteRoot, oldRootName);
        string newRoot = Path.Combine(suiteRoot, newRootName);

        if (!Directory.Exists(oldRoot))
            return MoveSuiteModuleFolder(suiteRoot, newRootName, move);

        if (Directory.Exists(newRoot))
            return new(FoldersDataMigrationOutcome.BothExist, null, oldRootName, newRootName);

        try
        {
            move(oldRoot, newRoot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(FoldersDataMigrationOutcome.Failed, ex, oldRootName, newRootName);
        }

        string oldModule = Path.Combine(newRoot, ModulesFolderName, OldAppId);
        string newModule = Path.Combine(newRoot, ModulesFolderName, NewAppId);
        if (!Directory.Exists(oldModule))
            return new(FoldersDataMigrationOutcome.Moved, null, oldRootName, newRootName);

        if (Directory.Exists(newModule))
            return new(FoldersDataMigrationOutcome.MovedModuleFolderKept, null, oldRootName, newRootName);

        try
        {
            move(oldModule, newModule);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(FoldersDataMigrationOutcome.MovedModuleFolderNotRenamed, ex, oldRootName, newRootName);
        }
        return new(FoldersDataMigrationOutcome.Moved, null, oldRootName, newRootName);
    }

    private static FoldersDataMigrationResult MoveSuiteModuleFolder(
        string suiteRoot, string newRootName, Action<string, string> move)
    {
        string oldName = Path.Combine(ModulesFolderName, OldAppId);
        string newName = Path.Combine(newRootName, ModulesFolderName, NewAppId);
        string oldModule = Path.Combine(suiteRoot, oldName);
        string newModule = Path.Combine(suiteRoot, newName);

        if (!Directory.Exists(oldModule))
            return new(FoldersDataMigrationOutcome.NothingToMove, null, oldName, newName);

        if (Directory.Exists(newModule))
            return new(FoldersDataMigrationOutcome.BothExist, null, oldName, newName);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(newModule)!);
            move(oldModule, newModule);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(FoldersDataMigrationOutcome.Failed, ex, oldName, newName);
        }
        return new(FoldersDataMigrationOutcome.Moved, null, oldName, newName);
    }

    private const string AppsFolderName = "apps";
}
public enum FoldersDataMigrationOutcome
{
    NothingToMove,
    Moved,
    MovedModuleFolderKept,
    MovedModuleFolderNotRenamed,
    BothExist,
    Failed,
}

public sealed record FoldersDataMigrationResult(
    FoldersDataMigrationOutcome Outcome, Exception? Error, string From = "", string To = "");
