using System.Diagnostics.Tracing;
using System.Reflection;
using Deckle.Diagnostics;
using Xunit;

namespace Deckle.Lighting.Ambient.Tests;

[Trait("Category", "observability")]
public sealed class SummaryTagTests
{
    [Fact]
    public void ThePushHeartbeatCarriesTheSummaryTag()
    {
        MethodInfo method = typeof(DeckleAmbientSource).GetMethod(nameof(DeckleAmbientSource.Heartbeat))!;
        EventAttribute attribute = method.GetCustomAttribute<EventAttribute>()!;

        Assert.True(ObservationTags.IsSummary(attribute.Tags), "Heartbeat lost its Summary tag");
    }
}
