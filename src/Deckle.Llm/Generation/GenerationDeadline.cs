namespace Deckle.Llm;

public static class GenerationDeadline
{
    public static readonly TimeSpan HardCap = TimeSpan.FromMinutes(60);
}
