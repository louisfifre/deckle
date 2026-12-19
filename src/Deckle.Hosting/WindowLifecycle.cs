using Deckle.Diagnostics;
using Microsoft.UI.Xaml;

namespace Deckle.Hosting;

public static class WindowLifecycle
{
    public static T CreateOrLog<T>(string name, Func<T> create)
        where T : Window
    {
        T window;
        try
        {
            window = create();
        }
        catch (Exception ex)
        {
            DeckleWindowingSource.Log.WindowOpenFailed(name, ExceptionTypeName.Of(ex), ex.Message);
            throw;
        }
        DeckleWindowingSource.Log.WindowCreated(name);
        return window;
    }
}
