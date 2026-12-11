namespace Deckle.Installer;

internal sealed record CliArgs(bool Uninstall, bool AssumeYes)
{
    public static CliArgs Parse(string[] args)
    {
        bool uninstall = false, yes = false;

        foreach (string arg in args)
        {
            switch (arg.ToLowerInvariant())
            {
                case "--uninstall":
                    uninstall = true;
                    break;
                case "-y":
                case "--yes":
                    yes = true;
                    break;
            }
        }

        return new CliArgs(uninstall, yes);
    }
}
