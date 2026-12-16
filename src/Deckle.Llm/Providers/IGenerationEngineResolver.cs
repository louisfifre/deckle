namespace Deckle.Llm;

public interface IGenerationEngineResolver
{
    IGenerationEngine? Resolve(string providerId);
}
