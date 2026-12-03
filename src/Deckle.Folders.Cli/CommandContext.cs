namespace Deckle.Folders.Cli;

// What a command runs on: the module directory of the Folders app (its stores
// live there) and the inputs it was given.
internal sealed class CommandContext(string moduleDirectory, IReadOnlyDictionary<string, string> inputs)
{
    public string ModuleDirectory { get; } = moduleDirectory;

    public string Input(string name) => inputs[name];

    // A new store each run: the process lives for one command.
    public ItemPropertyStore Properties() => new(ModuleDirectory);
}
