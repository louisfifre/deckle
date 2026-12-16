using System.IO;

namespace Deckle.Core;

public sealed record AppRoots(string UserDataRoot, string DiagnosticsDirectory)
{
    public const string AppsFolderName = "apps";
    public const string DiagnosticsFolderName = "diagnostics";

    public static AppRoots For(AppIdentity identity, string suiteRoot)
    {
        string diagnostics = Path.Combine(suiteRoot, DiagnosticsFolderName);
        return identity.IsSuiteApp
            ? new AppRoots(suiteRoot, diagnostics)
            : new AppRoots(
                Path.Combine(suiteRoot, AppsFolderName, identity.Id),
                Path.Combine(diagnostics, identity.Id));
    }
}
