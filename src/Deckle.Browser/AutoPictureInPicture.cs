namespace Deckle.Browser;

/// <summary>What a picture-in-picture window does when the person leaves a page and comes back.</summary>
public enum PictureInPictureMove
{
    /// <summary>Nothing changes.</summary>
    None,

    /// <summary>The video goes into a picture-in-picture window.</summary>
    Enter,

    /// <summary>The video comes out of its window, back into the page.</summary>
    Exit,
}

// The rule of the automatic picture-in-picture, apart from the window. A video
// that plays with sound goes on in a window when its tab is left; coming back
// takes it out again, but only when the browser put it there: a window the
// person opened themselves stays where they put it.
public static class AutoPictureInPicture
{
    /// <summary>What to do with the page of a tab being left.</summary>
    public static PictureInPictureMove OnLeave(bool playing, bool muted) =>
        playing && !muted ? PictureInPictureMove.Enter : PictureInPictureMove.None;

    /// <summary>What to do with the page of a tab shown again.</summary>
    public static PictureInPictureMove OnReturn(bool enteredAutomatically) =>
        enteredAutomatically ? PictureInPictureMove.Exit : PictureInPictureMove.None;
}
