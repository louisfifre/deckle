using System.Diagnostics;
using Deckle.Shell.Taskbar;
using Deckle.Shell.Taskbar.Harness;

try
{
    return args.Length > 0 && args[0] == "customizer"
        ? await CustomizerCommand.RunAsync(args[1..])
        : await HarnessCommand.RunAsync(args);
}
catch (Exception exception)
{
    Console.Error.WriteLine("harness: " + exception);
    return 1;
}

