namespace Deckle.Llm;

public interface IGenerationEngine
{
    GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken);
}
