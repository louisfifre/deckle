using System.Text;

namespace Deckle.Folders.Cli;

// The plain English usage --help prints.
internal static class HelpText
{
    public static string Overview()
    {
        var text = new StringBuilder(Wording.Get("Help.Overview")).AppendLine().AppendLine();
        foreach (CommandSpec spec in CommandCatalog.All)
        {
            text.Append("  ").AppendLine(Wording.Get(spec.UsageKey));
        }
        return text.AppendLine().AppendLine(Wording.Get("Help.Footer")).ToString();
    }

    public static string Of(CommandSpec spec)
    {
        var text = new StringBuilder();
        text.AppendLine(Wording.Get("Help.Usage")).Append("  deckle-folders ").AppendLine(Wording.Get(spec.UsageKey)).AppendLine();
        text.AppendLine(Wording.Get(spec.SummaryKey)).AppendLine().AppendLine(Wording.Get("Help.Inputs"));
        foreach (CommandInput input in spec.Inputs) text.Append("  ").AppendLine(Wording.Get(input.WordingKey));
        return text.ToString();
    }
}
