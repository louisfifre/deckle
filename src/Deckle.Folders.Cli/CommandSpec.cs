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
    // A command with no second word (describe, sort) has an empty Name.
    public string Words => Name.Length == 0 ? Group : $"{Group} {Name}";
}

// A named input. A flag takes no value: it is there or it is not. An input
// that is not Required may be left out.
internal sealed record CommandInput(string Name, string WordingKey, bool Required = true, bool IsFlag = false);
