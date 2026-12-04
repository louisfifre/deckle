namespace Deckle.Folders.Cli;

// The seam of the command line: the arguments of one call in, one JSON document
// (or the help text) on the writer, the exit code out. The module directory is
// the Folders app's, so what is written here is what the person sees there.
internal sealed class AgentCommandHandler(string moduleDirectory, AgentServices services)
{
    private const string Unknown = "unknown";

    public int Run(string[] args, TextWriter output, CancellationToken cancel = default)
    {
        string command = Unknown;
        try
        {
            if (args.Length == 0) throw new CommandFailure("Error.NoCommand", "Reason.NoCommand");
            if (IsHelp(args[0]) || args[0] == "help" || (args.Length == 1 && IsGroup(args[0])))
            {
                output.WriteLine(HelpText.Overview());
                return 0;
            }

            CommandSpec spec = CommandCatalog.All.FirstOrDefault(s => s.Group == args[0]
                    && (s.Name.Length == 0 || (args.Length > 1 && s.Name == args[1])))
                ?? throw new CommandFailure("Error.UnknownCommand", "Reason.UnknownCommand", string.Join(' ', args.Take(2)));
            command = spec.Words;

            string[] rest = [.. args.Skip(spec.Name.Length == 0 ? 1 : 2)];
            if (rest.Any(IsHelp))
            {
                output.WriteLine(HelpText.Of(spec));
                return 0;
            }

            var context = new CommandContext(moduleDirectory, CommandLineParser.Parse(spec, rest), services, output, cancel);
            output.WriteLine(JsonOutput.Of(spec.Run(context)));
            DeckleFoldersSource.Log.AgentCommandRan(command);
            return 0;
        }
        catch (CommandFailure failure)
        {
            return Fail(command, failure, output);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(command, new CommandFailure("Error.Failed", "Reason.Failed", ex.GetType().Name), output);
        }
    }

    private static bool IsHelp(string word) => word is "--help" or "-h" or "-?";

    private static bool IsGroup(string word) => CommandCatalog.All.Any(s => s.Group == word && s.Name.Length > 0);

    private static int Fail(string command, CommandFailure failure, TextWriter output)
    {
        output.WriteLine(JsonOutput.OfFailure(failure));
        DeckleFoldersSource.Log.AgentCommandFailed(command, failure.ReasonKey);
        return 1;
    }
}
