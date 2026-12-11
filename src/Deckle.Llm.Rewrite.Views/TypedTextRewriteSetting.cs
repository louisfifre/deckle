namespace Deckle.Llm.Rewrite.Views;

public sealed record TypedTextRewriteSetting(
    Func<bool> Read,
    Action<bool> Write);
