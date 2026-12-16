namespace Deckle.Browser;

public enum PictureInPictureMove
{
    None,

    Enter,

    Exit,
}

public static class AutoPictureInPicture
{
    public static PictureInPictureMove OnLeave(bool playing, bool muted) =>
        playing && !muted ? PictureInPictureMove.Enter : PictureInPictureMove.None;

    public static PictureInPictureMove OnReturn(bool enteredAutomatically) =>
        enteredAutomatically ? PictureInPictureMove.Exit : PictureInPictureMove.None;
}
