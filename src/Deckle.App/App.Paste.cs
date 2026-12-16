using Deckle.Hosting;
using System.Diagnostics;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Paste.Views;

namespace Deckle.App;

public partial class App
{
    private const string PasteToFolderDataFolder = "paste-to-folder";

    private PasteWindow? _pasteWindow;

    private void ShowPasteWindowLazy()
    {
        EnsurePasteWindow().ShowAndActivate();
        DeckleAppSource.Log.WindowOpened("paste-to-folder");
    }

    private PasteWindow EnsurePasteWindow()
    {
        if (_pasteWindow is null)
        {
            var sw = Stopwatch.StartNew();
            var window = WindowLifecycle.CreateOrLog("paste-to-folder",
                () => new PasteWindow(AppPaths.GetModuleDirectory(PasteToFolderDataFolder)));
            WindowPlacement.Restore(window, SecondaryWindowPlacement.PasteToFolder, keepSize: true);
            window.AppWindow.Closing += (_, _) =>
                WindowPlacement.Save(window, SecondaryWindowPlacement.PasteToFolder);
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_pasteWindow, window)) _pasteWindow = null;
            };

            _pasteWindow = window;
            WindowTheme.Apply(window);
            DeckleWindowingSource.Log.WindowLoadComplete("paste-to-folder", sw.ElapsedMilliseconds);
        }
        return _pasteWindow;
    }
}
