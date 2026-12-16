using Deckle.Core;
using Deckle.Hosting;

namespace Deckle.Folders.App;

public static class Program
{
    public const string AppId = "folders";

    public static FoldersDataMigrationResult DataMigration { get; private set; } =
        new(FoldersDataMigrationOutcome.NothingToMove, null);

    [STAThread]
    static void Main()
    {
        AppIdentity.Use(AppIdentity.Create(AppId));
        if (StagedUpdate.TryHandOff()) return;

        if (!App.IsSelfCheckMode(Environment.GetCommandLineArgs()))
        {
            string? rootOverride = Environment.GetEnvironmentVariable(AppPaths.DataRootEnvVar);
            string suiteRoot = string.IsNullOrWhiteSpace(rootOverride)
                ? DefaultDataRoot.Resolve()
                : Path.GetFullPath(rootOverride);
            DataMigration = FoldersDataMigration.Run(suiteRoot);
        }

        global::WinRT.ComWrappersSupport.InitializeComWrappers();
        global::Microsoft.UI.Xaml.Application.Start((p) =>
        {
            var context = new global::Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(
                global::Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread());
            global::System.Threading.SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }
}
