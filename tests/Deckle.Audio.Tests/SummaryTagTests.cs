using System.Diagnostics.Tracing;
using System.Reflection;
using Deckle.Diagnostics;
using Xunit;

namespace Deckle.Audio.Tests;

[Trait("Category", "observability")]
public sealed class SummaryTagTests
{
    [Fact]
    public void TheCaptureSummaryCarriesTheSummaryTag()
    {
        MethodInfo method = typeof(DeckleAudioSource).GetMethod(nameof(DeckleAudioSource.CaptureCompleted))!;
        EventAttribute attribute = method.GetCustomAttribute<EventAttribute>()!;

        Assert.True(ObservationTags.IsSummary(attribute.Tags), "CaptureCompleted lost its Summary tag");
    }
}
