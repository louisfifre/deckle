using System.Globalization;
using Deckle.Localization;

namespace Deckle.Paste.Views;

internal static class PasteText
{
    private const string Library = "Deckle.Paste.Views";

    public static string Get(string key) => Loc.GetFrom(Library, key);

    public static string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);

    public static string ForSaveError(string? error) => error switch
    {
        PasteSaveErrors.NoFolder => Get("Paste_Error_NoFolder"),
        PasteSaveErrors.FolderMissing => Get("Paste_Error_FolderMissing"),
        PasteSaveErrors.NothingToSave => Get("Paste_Error_NothingToSave"),
        PasteSaveErrors.SourceMissing => Get("Paste_Error_SourceMissing"),
        PasteSaveErrors.WriteFailed => Get("Paste_Error_WriteFailed"),
        null or "" => Get("Paste_Error_WriteFailed"),
        _ => error,
    };
}
