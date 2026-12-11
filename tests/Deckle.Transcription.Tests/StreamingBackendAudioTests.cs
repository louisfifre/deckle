using System;
using System.Collections.Generic;
using Deckle.Transcription;
using Xunit;

namespace Deckle.Transcription.Tests;

[Trait("Category", "unit")]
public class StreamingBackendAudioTests
{
    [Fact]
    public void ConcatPreservesOrderAndTotalLength()
    {
        var chunks = new List<float[]>
        {
            new[] { 1f, 2f },
            new[] { 3f, 4f, 5f },
            new[] { 6f },
        };

        float[] flat = TranscriptionEngine.ConcatSamples(chunks);

        Assert.Equal(new[] { 1f, 2f, 3f, 4f, 5f, 6f }, flat);
    }

    [Fact]
    public void ConcatOfEmptyListIsEmpty()
    {
        float[] flat = TranscriptionEngine.ConcatSamples(new List<float[]>());

        Assert.Empty(flat);
    }

    [Fact]
    public void ConcatKeepsEmptyChunksWithoutGaps()
    {
        var chunks = new List<float[]>
        {
            new[] { 1f },
            Array.Empty<float>(),
            new[] { 2f, 3f },
        };

        float[] flat = TranscriptionEngine.ConcatSamples(chunks);

        Assert.Equal(new[] { 1f, 2f, 3f }, flat);
    }
}
