using Deckle.Llm.Rewrite;
using Xunit;

namespace Deckle.Llm.Rewrite.Tests;

[Trait("Category", "regression")]
public sealed class PromptLineBreaksTests
{
    [Fact]
    public void SavedPromptsComeOutOfNormalizationWithLineFeedsOnly()
    {
        var settings = new LlmSettings
        {
            Profiles =
            [
                new RewriteProfile { Id = "bare-cr", SystemPrompt = "a\rb\r\rc" },
                new RewriteProfile { Id = "crlf", SystemPrompt = "a\r\nb" },
            ],
        };

        LlmSettingsNormalizer.Apply(settings);

        Assert.Equal("a\nb\n\nc", settings.Profiles[0].SystemPrompt);
        Assert.Equal("a\nb", settings.Profiles[1].SystemPrompt);
    }
}
