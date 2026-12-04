using Deckle.Browser;
using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class AutoPictureInPictureTests
{
    [Theory]
    [InlineData(true, false, PictureInPictureMove.Enter)]
    [InlineData(true, true, PictureInPictureMove.None)]
    [InlineData(false, false, PictureInPictureMove.None)]
    [InlineData(false, true, PictureInPictureMove.None)]
    public void Leaving_enters_only_for_a_video_that_plays_with_sound(bool playing, bool muted, PictureInPictureMove expected) =>
        Assert.Equal(expected, AutoPictureInPicture.OnLeave(playing, muted));

    [Fact]
    public void Returning_exits_what_the_browser_entered() =>
        Assert.Equal(PictureInPictureMove.Exit, AutoPictureInPicture.OnReturn(true));

    [Fact]
    public void Returning_leaves_a_window_the_person_opened() =>
        Assert.Equal(PictureInPictureMove.None, AutoPictureInPicture.OnReturn(false));
}
