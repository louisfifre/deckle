using Deckle.Core;
using Deckle.Hosting;

namespace Deckle.Projects.App;

public static class Program
{
    public const string AppId = "projects";

    public static ProjectsDataCopyResult DataCopy { get; private set; } =
        new(ProjectsDataCopyOutcome.NothingToCopy, null);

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
            DataCopy = ProjectsDataCopy.Run(suiteRoot);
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
