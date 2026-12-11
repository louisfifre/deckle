namespace Deckle.Projects;

public sealed record ScriptMenuEntry(
    string Id,
    string Label,
    string Script,
    string Arguments,
    IReadOnlyList<string> Variants)
{
    public bool Gives(ActionRef action) =>
        string.Equals(Id, action.Id, StringComparison.Ordinal)
        && (action.Variant is null || Variants.Contains(action.Variant, StringComparer.Ordinal));

    public bool GivesPin(PinnedAction pin) =>
        Gives(pin.Action) && string.Equals(Script, pin.Script, StringComparison.Ordinal);
}
