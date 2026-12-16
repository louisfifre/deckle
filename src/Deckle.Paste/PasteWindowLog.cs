using Deckle.Diagnostics;

namespace Deckle.Paste;

public static class PasteWindowLog
{
    public static void ClipboardUnreadable(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        DecklePasteSource.Log.PasteReadFailed(
            PasteFailureReason.ClipboardUnreadable.ToString(), ExceptionTypeName.Of(ex), ex.HResult);
    }

    public static void NothingToSave() =>
        DecklePasteSource.Log.PasteReadFailed(PasteFailureReason.NothingToSave.ToString(), "", 0);

    public static void FolderPickerFailed(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        DecklePasteSource.Log.FolderPickerFailed(ExceptionTypeName.Of(ex), ex.HResult);
    }

    public static void ThumbnailFailed(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        DecklePasteSource.Log.ThumbnailFailed(ExceptionTypeName.Of(ex), ex.HResult);
    }
}
