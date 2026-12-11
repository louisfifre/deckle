using System.Diagnostics.Tracing;
using System.Reflection;
using Deckle.Diagnostics;
using Xunit;

namespace Deckle.Input.Tests;

[Trait("Category", "observability")]
public sealed class SummaryTagTests
{
    [Fact]
    public void AnInputRollupCarriesTheSummaryTag()
    {
        const string eventName = nameof(DeckleInputSource.KeyboardRollup);
        MethodInfo method = typeof(DeckleInputSource).GetMethod(eventName)!;
        EventAttribute attribute = method.GetCustomAttribute<EventAttribute>()!;

        Assert.True(ObservationTags.IsSummary(attribute.Tags), $"{eventName} lost its Summary tag");
    }
}
