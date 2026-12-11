using Deckle.Core;
using Deckle.Hosting;

namespace Deckle.Movies.App;

public static class Program
{
    public const string AppId = "movies";

    [STAThread]
    static void Main()
    {
        AppIdentity.Use(AppIdentity.Create(AppId));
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
