namespace Deckle.Paste;

public static class PasteSaveErrors
{
    public const string NoFolder = "Choose a folder first.";
    public const string FolderMissing = "The folder no longer exists. Choose another one.";
    public const string NothingToSave = "The clipboard holds nothing to save.";
    public const string SourceMissing = "A copied file no longer exists.";
    public const string WriteFailed = "The file could not be written in the folder.";

    internal static string For(PasteFailureReason reason) => reason switch
    {
        PasteFailureReason.NoFolder => NoFolder,
        PasteFailureReason.FolderMissing => FolderMissing,
        PasteFailureReason.NothingToSave => NothingToSave,
        PasteFailureReason.SourceMissing => SourceMissing,
        _ => WriteFailed,
    };
}

internal enum PasteFailureReason
{
    NoFolder,
    FolderMissing,
    NothingToSave,
    SourceMissing,
    WriteFailed,
    ClipboardUnreadable,
}

internal enum PasteKind
{
    Text,
    Image,
    Files,
}
