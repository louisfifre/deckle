namespace Deckle.Folders.Cli;

// What a command runs on: the module directory of the Folders app (its stores
// live there), the inputs it was given, the seams to the outside (the
// describer, the Recycle Bin) and the writer a command prints its progress
// lines on.
internal sealed class CommandContext(
    string moduleDirectory,
    IReadOnlyDictionary<string, string> inputs,
    AgentServices services,
    TextWriter output,
    CancellationToken cancel = default)
{
    public string ModuleDirectory { get; } = moduleDirectory;

    public AgentServices Services { get; } = services;

    // Raised when the person or the agent stops the process (Ctrl+C): a command
    // that measures stops and prints what it has.
    public CancellationToken Cancel { get; } = cancel;

    public string Input(string name) => inputs[name];

    // An input or flag the command allows and the call may leave out.
    public bool Has(string name) => inputs.ContainsKey(name);

    public string? Optional(string name) => inputs.GetValueOrDefault(name);

    // A new store each run: the process lives for one command.
    public ItemPropertyStore Properties() => new(ModuleDirectory);

    // One JSON line before the final document: {"done":n,"total":m}.
    public void Progress(int done, int total)
    {
        lock (output) output.WriteLine(JsonOutput.Of(new { done, total }));
    }
}
