using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

/// <summary>The thin strip on the open panel's right edge: it shows the
/// west-east resize cursor, and the window reads its pointer events to set the
/// panel's width (BrowserWindow.PanelWidth). Transparent, not a tab stop.</summary>
public sealed partial class PanelResizeGrip : Grid
{
    public PanelResizeGrip()
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
    }
}
