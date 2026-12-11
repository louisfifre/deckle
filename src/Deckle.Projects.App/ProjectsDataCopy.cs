namespace Deckle.Projects.App;

public static class ProjectsDataCopy
{
    public const string ModuleId = "projects";

    public static ProjectsDataCopyResult Run(string suiteRoot)
    {
        string oldName = Path.Combine("modules", ModuleId);
        string newName = Path.Combine("apps", Program.AppId, "modules", ModuleId);
        string oldModule = Path.Combine(suiteRoot, oldName);
        string newModule = Path.Combine(suiteRoot, newName);

        if (Directory.Exists(newModule))
            return new(ProjectsDataCopyOutcome.AlreadyHasData, null, oldName, newName);

        string[] files = Directory.Exists(oldModule) ? Directory.GetFiles(oldModule) : [];
        if (files.Length == 0)
            return new(ProjectsDataCopyOutcome.NothingToCopy, null, oldName, newName);

        string staging = newModule + ".copying";
        try
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
            Directory.CreateDirectory(staging);
            foreach (string file in files)
                File.Copy(file, Path.Combine(staging, Path.GetFileName(file)));
            Directory.Move(staging, newModule);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            return new(ProjectsDataCopyOutcome.Failed, ex, oldName, newName);
        }
        return new(ProjectsDataCopyOutcome.Copied, null, oldName, newName, files.Length);
    }
}

public enum ProjectsDataCopyOutcome
{
    NothingToCopy,
    Copied,
    AlreadyHasData,
    Failed,
}

public sealed record ProjectsDataCopyResult(
    ProjectsDataCopyOutcome Outcome, Exception? Error, string From = "", string To = "", int Files = 0);
