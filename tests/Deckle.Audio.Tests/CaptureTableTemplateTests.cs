using System.Diagnostics.Tracing;
using System.Reflection;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Audio.Tests;

[Trait("Category", "unit")]
public sealed class CaptureTableTemplateTests
{
    public static TheoryData<string, object?[], object?[]> Rows => new()
    {
        {
            nameof(DeckleAudioSource.CaptureCompleted),
            [0.5, 1, 1600, 0.0, 0.0, -120.0],
            [9999.9, 99999, 99999999, 1.0, 1.0, -9.5]
        },
        {
            nameof(DeckleAudioSource.CaptureDrainDetail),
            [0L, 0, 0],
            [99999L, 9999, 99]
        },
        {
            nameof(DeckleAudioSource.RecordingTailSummaryDetail),
            [50, -9.5, "active"],
            [600, -120.0, "silent"]
        },
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public void ColumnsHoldAcrossNarrowAndWideValues(string eventName, object?[] narrow, object?[] wide)
    {
        MethodInfo method = typeof(DeckleAudioSource).GetMethod(eventName)
            ?? throw new InvalidOperationException($"no event {eventName}");
        string message = method.GetCustomAttribute<EventAttribute>()?.Message
            ?? throw new InvalidOperationException($"{eventName} has no Message");

        Assert.Null(TableTemplate.Breach(message, narrow, wide));
    }
}
