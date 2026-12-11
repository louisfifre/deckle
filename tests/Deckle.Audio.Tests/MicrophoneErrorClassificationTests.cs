using Xunit;

namespace Deckle.Audio.Tests;

public sealed class MicrophoneErrorClassificationTests
{
    [Theory]
    [Trait("Category", "unit")]
    [InlineData(0u, MicErrorKind.None)]
    [InlineData(0x80070490u, MicErrorKind.NotDetected)]
    [InlineData(0x88890004u, MicErrorKind.NotDetected)]
    [InlineData(0x8889000Au, MicErrorKind.InUse)]
    [InlineData(0xFFFFD8F4u, MicErrorKind.NotDetected)]
    [InlineData(0x80004005u, MicErrorKind.Unavailable)]
    public void AnErrorCodeKeepsTheKindTheProbeGivesIt(uint code, MicErrorKind expected)
    {
        Assert.Equal(expected, MicrophoneCapture.ClassifyError(code));
    }
}
