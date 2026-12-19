namespace Deckle.Autocorrect.Views;

public static class ParagraphCorrectionSection
{
    public static bool IsShown(bool rewritePresent, bool autocorrectOn) =>
        rewritePresent && autocorrectOn;

    public static bool BarIsShown(bool switchOn, ParagraphCorrectionSetup setup) =>
        switchOn && setup != ParagraphCorrectionSetup.None;

    public static ParagraphBarText BarFor(ParagraphCorrectionSetup setup) => setup switch
    {
        ParagraphCorrectionSetup.OllamaNotRunning => new(
            "AutocorrectPage_ParagraphBar_OllamaNotRunning_Title",
            "AutocorrectPage_ParagraphBar_OllamaNotRunning_Message_Format",
            HasAction: false),
        ParagraphCorrectionSetup.ModelMissing => new(
            "AutocorrectPage_ParagraphBar_ModelMissing_Title_Format",
            "AutocorrectPage_ParagraphBar_ModelMissing_Message_Format",
            HasAction: false),
        ParagraphCorrectionSetup.ProviderOff => new(
            "AutocorrectPage_ParagraphBar_ProviderOff_Title",
            "AutocorrectPage_ParagraphBar_ProviderOff_Message",
            HasAction: true),
        _ => new(null, null, HasAction: false),
    };
}

public enum ParagraphCorrectionSetup
{
    None,
    OllamaNotRunning,
    ModelMissing,
    ProviderOff,
}

public readonly record struct ParagraphBarText(string? TitleKey, string? MessageKey, bool HasAction);
