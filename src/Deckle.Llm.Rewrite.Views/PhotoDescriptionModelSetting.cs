namespace Deckle.Llm.Rewrite.Views;

public sealed record PhotoDescriptionModelSetting(
    Func<PhotoDescriptionModelPick?> Read,
    Action<PhotoDescriptionModelPick?> Write);

public sealed record PhotoDescriptionModelPick(string ProviderId, string Model);
