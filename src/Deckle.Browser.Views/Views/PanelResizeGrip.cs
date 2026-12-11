using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

public sealed partial class PanelResizeGrip : Grid
{
    public PanelResizeGrip()
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
    }
}
