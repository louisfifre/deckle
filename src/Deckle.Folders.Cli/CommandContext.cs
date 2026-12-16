namespace Deckle.Folders.Cli;

internal sealed class CommandContext(
    string moduleDirectory,
    IReadOnlyDictionary<string, string> inputs,
    AgentServices services,
    TextWriter output,
    CancellationToken cancel = default)
{
    public string ModuleDirectory { get; } = moduleDirectory;

    public AgentServices Services { get; } = services;

    public CancellationToken Cancel { get; } = cancel;

    public string Input(string name) => inputs[name];

    public bool Has(string name) => inputs.ContainsKey(name);

    public string? Optional(string name) => inputs.GetValueOrDefault(name);

    public ItemPropertyStore Properties() => new(ModuleDirectory);

    public void Progress(int done, int total)
    {
        lock (output) output.WriteLine(JsonOutput.Of(new { done, total }));
    }
}
