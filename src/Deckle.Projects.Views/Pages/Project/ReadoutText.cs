namespace Deckle.Projects.Views;

internal static class ReadoutText
{
    public static ReadoutsModel Of(ProjectReading? reading, AgentEstimate? agent, bool agentRead)
    {
        string unknown = ProjectsText.Get("Project_Unknown");

        string version = reading switch
        {
            null => "",
            { Git: RepositoryState.Unreadable, Version.Tag: null } => unknown,
            _ => reading.Version.Tag ?? ProjectsText.Get("Project_NoVersion"),
        };
        VersionReading? detail = reading is { } r && r.Version.ShowsDetail ? r.Version : null;

        string uncommitted = reading switch
        {
            null => "",
            { Git: RepositoryState.NotARepository } => ProjectsText.Get("Project_NotARepository"),
            { Git: RepositoryState.Unreadable } => unknown,
            { UncommittedFiles: null } => unknown,
            { UncommittedFiles: 0 } => ProjectsText.Get("Project_Nothing"),
            { UncommittedFiles: 1 } => ProjectsText.Get("Project_FilesOne"),
            { UncommittedFiles: int count } => ProjectsText.Format("Project_FilesMany_Format", count),
        };

        string tokens = agent is not null
            ? ProjectsText.Format("Project_Tokens_Format", agent.Tokens)
            : agentRead ? unknown : "";
        string? tooltip = agent?.IsTruncated == true ? ProjectsText.Get("Project_TokensFloor") : null;

        string? gitNote = reading is { GitNotInstalled: true } ? ProjectsText.Get("Project_GitNotFound") : null;

        return new ReadoutsModel(version, detail, uncommitted, tokens, tooltip, gitNote);
    }
}
