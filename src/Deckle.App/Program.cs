using System.Diagnostics;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.App;

public static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (ProdUpdate.TryHandOff(args)) return;
        if (CrashSupervisor.TryRun(args)) return;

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
