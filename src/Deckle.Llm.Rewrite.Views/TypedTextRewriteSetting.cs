namespace Deckle.Llm.Rewrite.Views;

// "Rewrite typed text", as the Rewriting page edits it: Autocorrect's
// paragraph correction (AutocorrectSettings.ParagraphCorrection), which this
// library does not reference. The host that knows both hands the page these
// two functions (LlmSettingsModule.TypedTextRewrite), as it hands
// PhotoDescriptionModel. Unset, the page shows no Autocorrect section.
public sealed record TypedTextRewriteSetting(
    Func<bool> Read,
    Action<bool> Write);
