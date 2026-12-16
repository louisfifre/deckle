namespace Deckle.Projects;

public interface IScriptMenuReader
{
    Task<ScriptMenuListing> ListAsync(string projectPath, CancellationToken cancellation);
}
