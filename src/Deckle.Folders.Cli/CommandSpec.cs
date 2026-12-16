namespace Deckle.Folders.Cli;

internal sealed record CommandSpec(
    string Group,
    string Name,
    string UsageKey,
    string SummaryKey,
    IReadOnlyList<CommandInput> Inputs,
    Func<CommandContext, object> Run)
{
    public string Words => Name.Length == 0 ? Group : $"{Group} {Name}";
}

internal sealed record CommandInput(string Name, string WordingKey, bool Required = true, bool IsFlag = false);
