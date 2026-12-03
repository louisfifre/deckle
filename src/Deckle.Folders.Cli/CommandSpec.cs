namespace Deckle.Folders.Cli;

// One command: its words, its named inputs (all required) and what it does.
// Usage, Summary and each input's wording are keys of Wording.resx.
internal sealed record CommandSpec(
    string Group,
    string Name,
    string UsageKey,
    string SummaryKey,
    IReadOnlyList<CommandInput> Inputs,
    Func<CommandContext, object> Run)
{
    public string Words => $"{Group} {Name}";
}

internal sealed record CommandInput(string Name, string WordingKey);
