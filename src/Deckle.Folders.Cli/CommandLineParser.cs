namespace Deckle.Folders.Cli;

// Reads "--name value" and "--name=value" after the command's two words.
// An input is required unless its spec says otherwise, a flag takes no value,
// none may be given twice, and nothing else is accepted: an agent that misspells an input is told so.
internal static class CommandLineParser
{
    public static Dictionary<string, string> Parse(CommandSpec spec, IReadOnlyList<string> words)
    {
        var inputs = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < words.Count; i++)
        {
            string word = words[i];
            if (!word.StartsWith("--", StringComparison.Ordinal)) throw Bad("Reason.StrayWord", word);

            string name = word[2..];
            string? value = null;
            int equals = name.IndexOf('=');
            if (equals >= 0)
            {
                value = name[(equals + 1)..];
                name = name[..equals];
            }

            CommandInput? known = spec.Inputs.FirstOrDefault(input => input.Name == name);
            if (known is null) throw Bad("Reason.UnknownInput", word);
            if (known.IsFlag)
            {
                if (value is not null) throw Bad("Reason.FlagWithValue", name);
                value = "";
            }
            else if (value is null)
            {
                if (i + 1 >= words.Count) throw Bad("Reason.InputWithoutValue", name);
                value = words[++i];
            }
            if (!inputs.TryAdd(name, value)) throw Bad("Reason.InputTwice", name);
        }

        foreach (CommandInput input in spec.Inputs)
        {
            if (input.Required && !inputs.ContainsKey(input.Name)) throw Bad("Reason.MissingInput", input.Name);
        }
        return inputs;
    }

    private static CommandFailure Bad(string reasonKey, string argument) => new("Error.BadInput", reasonKey, argument);
}
