using System.Diagnostics;
using Deckle.Core;

namespace Deckle.Viewer.App;

// The entry point WinUI would otherwise generate (DISABLE_XAML_GENERATED_MAIN),
// taken over for two reasons: the app's identity is declared before anything
// reads AppPaths, and the picture's decoding starts before XAML does.
public static class Program
{
    public const string AppId = "viewer";

    internal static Opening Opening { get; private set; } = null!;

    // Where the opening's measure is written, when asked (--measure <file>).
    internal static string? MeasureFile { get; private set; }

    internal static long MainTimestamp { get; private set; }

    [STAThread]
    static void Main(string[] args)
    {
        MainTimestamp = Stopwatch.GetTimestamp();
        AppIdentity.Use(AppIdentity.Create(AppId));

        string? path = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--measure" && i + 1 < args.Length) MeasureFile = args[++i];
            else path ??= args[i];
        }
        Opening = new Opening(path);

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
