using System.Diagnostics.Tracing;
using System.Reflection;
using Deckle.Diagnostics;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "observability")]
public sealed class SummaryTagTests
{
    [Fact]
    public void TheActivityRollupCarriesTheSummaryTag()
    {
        MethodInfo method = typeof(DeckleAutocorrectSource).GetMethod(nameof(DeckleAutocorrectSource.ActivityRollup))!;
        EventAttribute attribute = method.GetCustomAttribute<EventAttribute>()!;

        Assert.True(ObservationTags.IsSummary(attribute.Tags), "ActivityRollup lost its Summary tag");
    }
}
