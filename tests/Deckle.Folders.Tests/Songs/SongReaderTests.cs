using Xunit;

namespace Deckle.Folders.Tests;

// What a song's format holds reaches the Details pane's Song group: only the
// audio formats are read, a value the file lacks stays out, and a file that
// cannot be read gives no group instead of an error.
[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "unit")]
public sealed class SongReaderTests
{
    private sealed class FakeSource(Func<SongTags> answer) : ISongTagSource
    {
        public int Reads { get; private set; }

        public Task<SongTags> ReadAsync(string path, CancellationToken cancellation)
        {
            Reads++;
            return Task.FromResult(answer());
        }
    }

    [Theory]
    [InlineData("a.mp3")]
    [InlineData("a.FLAC")]
    [InlineData("a.m4a")]
    [InlineData("a.wav")]
    [InlineData("a.ogg")]
    [InlineData("a.wma")]
    public void EveryAudioFormatIsASong(string name) => Assert.True(SongFormats.IsSong(name));

    [Theory]
    [InlineData("a.jpg")]
    [InlineData("a.md")]
    [InlineData("mp3")]
    public void OtherFilesAreNotSongs(string name) => Assert.False(SongFormats.IsSong(name));

    [Fact]
    public async Task ASongGivesItsTags()
    {
        var source = new FakeSource(() => new SongTags("Blue", "Joni", "Blue", 1971, 3));

        SongTags tags = await SongReader.ReadAsync("x.mp3", TestContext.Current.CancellationToken, source);

        Assert.Equal(new SongTags("Blue", "Joni", "Blue", 1971, 3), tags);
        Assert.False(tags.IsEmpty);
    }

    [Fact]
    public async Task ATagWithoutAValueStaysOut()
    {
        var source = new FakeSource(() => new SongTags("  ", " Joni ", "", 0, 0));

        SongTags tags = await SongReader.ReadAsync("x.flac", TestContext.Current.CancellationToken, source);

        Assert.Equal(new SongTags(null, "Joni", null, null, null), tags);
    }

    [Fact]
    public void WindowsAnswersZeroForANumberTheFileDoesNotHold()
    {
        Assert.Equal(new SongTags("t", null, null, null, null), SongTags.Of("t", null, null, 0, 0).Normalised());
        Assert.Equal(new SongTags(null, null, null, 1999, 12), SongTags.Of(null, null, null, 1999, 12).Normalised());
    }

    [Fact]
    public async Task AFileThatIsNotASongIsNotAskedFor()
    {
        var source = new FakeSource(() => new SongTags("t", null, null, null, null));

        SongTags tags = await SongReader.ReadAsync("x.jpg", TestContext.Current.CancellationToken, source);

        Assert.True(tags.IsEmpty);
        Assert.Equal(0, source.Reads);
    }

    [Fact]
    public async Task AFailureGivesNoTagsInsteadOfAnError()
    {
        var source = new FakeSource(() => throw new IOException("locked"));

        SongTags tags = await SongReader.ReadAsync("x.ogg", TestContext.Current.CancellationToken, source);

        Assert.True(tags.IsEmpty);
    }

    [Fact]
    public async Task ACancellationIsNotAFailure()
    {
        var source = new FakeSource(() => throw new OperationCanceledException());

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => SongReader.ReadAsync("x.wav", TestContext.Current.CancellationToken, source));
    }

    [Fact]
    public async Task AMissingFileGivesNoTagsThroughWindows()
    {
        using var scratch = new ScratchFolder();

        SongTags tags = await SongReader.ReadAsync(Path.Combine(scratch.Path, "gone.mp3"), TestContext.Current.CancellationToken);

        Assert.True(tags.IsEmpty);
    }
}
