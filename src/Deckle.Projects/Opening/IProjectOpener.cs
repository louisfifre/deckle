namespace Deckle.Projects;

public interface IProjectOpener
{
    bool OpenInExplorer(string projectPath);

    bool OpenInTerminal(string projectPath);

    bool OpenScriptMenu(string projectPath);

    bool OpenWebPage(Uri page);
}
