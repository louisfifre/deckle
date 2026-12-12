using Deckle.Core;
using Deckle.Hosting;

namespace Deckle.Browser.App;

// The entry point WinUI would otherwise generate (DISABLE_XAML_GENERATED_MAIN
// in the csproj), taken over so the app's identity is declared before
// anything reads AppPaths: the data root, the log folder and the resident
// mutex all follow from it.
public static class Program
{
    public const string AppId = "browser";

    [STAThread]
    static void Main()
    {
        AppIdentity.Use(AppIdentity.Create(AppId));
        // A build staged by deploy-prod.ps1 takes this folder's place before
        // anything opens: the helper swaps it in and starts it (StagedUpdate).
        if (StagedUpdate.TryHandOff()) return;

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
