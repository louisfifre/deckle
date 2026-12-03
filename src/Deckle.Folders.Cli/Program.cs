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
        return new AgentCommandHandler(AppPaths.GetModuleDirectory(AppId)).Run(args, Console.Out);
    }
}
