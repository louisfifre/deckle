namespace Deckle.Llm.Rewrite.Tests;

internal static class LlmSettingsFixtures
{
    public static LlmSettings WithTwoProfiles() => new()
    {
        Profiles =
        [
            new RewriteProfile { Name = "Light", SystemPrompt = "Smooth the text." },
            new RewriteProfile { Name = "Structured", SystemPrompt = "Restructure the text." },
        ],
    };
}
