namespace Deckle.Diagnostics;

public static class CommandLineSwitches
{
    public static string Names(IEnumerable<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var names = new List<string>();
        foreach (string arg in args)
        {
            if (!arg.StartsWith("--", StringComparison.Ordinal)) continue;
            int equals = arg.IndexOf('=');
            names.Add(equals < 0 ? arg : arg[..equals]);
        }
        return names.Count == 0 ? "none" : string.Join(',', names);
    }
}
