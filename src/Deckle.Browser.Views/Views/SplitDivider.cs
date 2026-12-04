using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

public sealed partial class SplitDivider : Grid
{
    public SplitDivider()
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
    }
}
