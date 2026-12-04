using System.Text;
using Deckle.Core;

namespace Deckle.Folders.Cli;

// deckle-folders.exe. The identity is the Folders app's, declared before
// anything reads AppPaths, so the data root is the one the app resolves: no
// second copy of that code, and the same stores.
internal static class Program
{
    private const string AppId = "folders";

    private static int Main(string[] args)
    {
        AppIdentity.Use(AppIdentity.Create(AppId));
        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        return Run(args);
    }

    private static int Run(string[] args)
    {
        string moduleDirectory = AppPaths.GetModuleDirectory(AppId);

        // Ctrl+C stops a measuring (sizes, map) instead of killing the process:
        // the command prints what it has.
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            try { stop.Cancel(); } catch (ObjectDisposedException) { }
        };
        return new AgentCommandHandler(moduleDirectory, AgentServices.Production(moduleDirectory)).Run(args, Console.Out, stop.Token);
    }
}
