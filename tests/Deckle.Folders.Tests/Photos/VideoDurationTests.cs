using System.Diagnostics.Tracing;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Folders.Tests;

[Trait("Category", "unit")]
public sealed class VideoDurationTextTests
{
    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(7, "0:07")]
    [InlineData(59.9, "0:59")]
    [InlineData(754, "12:34")]
    [InlineData(3723, "1:02:03")]
    [InlineData(36000, "10:00:00")]
    public void ALengthIsWrittenAsAPlayerWritesIt(double seconds, string expected) =>
        Assert.Equal(expected, VideoDuration.Text(TimeSpan.FromSeconds(seconds)));
}

[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class VideoDurationReadTests
{
    [Fact]
    public async Task AVideoWindowsCannotReadHasNoLengthAndLogsNeitherNameNorPath()
    {
        using var scratch = new ScratchFolder();
        string path = scratch.File("not a video", "secret_clip.mp4");
        using var listener = new TestEventListener("Deckle-Folders");

        TimeSpan? length = await VideoDuration.ReadAsync(path, CancellationToken.None);

        Assert.Null(length);
        foreach (EventWrittenEventArgs e in listener.Events.Where(e => e.EventId == DeckleFoldersSource.EvtVideoDurationReadFailed))
        {
            Assert.Equal(".mp4", e.Payload?[0]);
            foreach (object? value in e.Payload ?? [])
            {
                string text = value?.ToString() ?? "";
                Assert.DoesNotContain("secret_clip", text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(scratch.Path, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
