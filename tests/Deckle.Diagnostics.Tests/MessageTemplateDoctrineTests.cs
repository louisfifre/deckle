using Deckle.TestSupport;
using Xunit;

namespace Deckle.Diagnostics.Tests;

[Trait("Category", "observability")]
public sealed class MessageTemplateDoctrineTests
{
    private static readonly Dictionary<string, string> KnownBreaches = new(StringComparer.Ordinal)
    {
    };

    [Fact]
    public void EveryTemplateFollowsTheShapeOfItsLevel()
    {
        IReadOnlyList<string> failures = TemplateDoctrine.Violations([typeof(DeckleCancellationSource), typeof(DeckleDiagnosticsSource), typeof(DeckleHotLoopSource), typeof(DeckleNetworkSource), typeof(DeckleResourceSource), typeof(DeckleSettingsUxSource), typeof(DeckleThemeSource), typeof(DeckleThreadingSource), typeof(DeckleWindowingSource)], KnownBreaches);

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }
}
