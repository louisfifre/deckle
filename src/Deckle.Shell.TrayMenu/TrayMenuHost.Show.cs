using System;
using Deckle.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Graphics;

namespace Deckle.Shell.TrayMenu;

public sealed partial class TrayMenuHost
{
    private const int CursorAnchorHalfExtent = 18;

    public void Show()
    {
        if (_disposed) return;

        if (_isVisible)
        {
            Hide("icon_click");
            return;
        }

        if (_lastDismissTick != 0)
        {
            long sinceDismiss = Environment.TickCount64 - _lastDismissTick;
            if (sinceDismiss < ReopenGuardMs)
            {
                DeckleShellTrayMenuSource.Log.ShowIgnoredAfterDismiss();
                DeckleShellTrayMenuSource.Log.ShowIgnoredAfterDismissDetail(sinceDismiss, ReopenGuardMs);
                return;
            }
        }

        DeckleShellTrayMenuSource.Log.ShowRequested();
        SyncItems();

        NativeMethods.RECT anchor = ResolveAnchor();
        TrayMenuSide side = ChooseSide(anchor);

        _isVisible = true;
        _carrier.ShowAt(anchor);
        _flyout.ShowAt(_carrier.Frame, new FlyoutShowOptions
        {
            ShowMode = FlyoutShowMode.Transient,
            Placement = ToPlacement(side),
        });

        DeckleShellTrayMenuSource.Log.FlyoutShownAt();
        DeckleShellTrayMenuSource.Log.FlyoutShownAtDetail(
            _windowName, side.ToString(), anchor.left, anchor.top, anchor.right, anchor.bottom);
    }

    private NativeMethods.RECT ResolveAnchor()
    {
        if (GetIconRect?.Invoke() is { } icon) return icon;

        NativeMethods.GetCursorPos(out POINT cursor);
        return new NativeMethods.RECT
        {
            left   = cursor.X - CursorAnchorHalfExtent,
            top    = cursor.Y - CursorAnchorHalfExtent,
            right  = cursor.X + CursorAnchorHalfExtent,
            bottom = cursor.Y + CursorAnchorHalfExtent,
        };
    }

    private static TrayMenuSide ChooseSide(NativeMethods.RECT anchor)
    {
        var center = new PointInt32((anchor.left + anchor.right) / 2, (anchor.top + anchor.bottom) / 2);
        RectInt32 work = DisplayArea.GetFromPoint(center, DisplayAreaFallback.Nearest).WorkArea;
        return TrayMenuPlacement.Choose(
            (anchor.left, anchor.top, anchor.right, anchor.bottom),
            (work.X, work.Y, work.X + work.Width, work.Y + work.Height));
    }

    private static FlyoutPlacementMode ToPlacement(TrayMenuSide side) => side switch
    {
        TrayMenuSide.Below   => FlyoutPlacementMode.BottomEdgeAlignedLeft,
        TrayMenuSide.LeftOf  => FlyoutPlacementMode.LeftEdgeAlignedBottom,
        TrayMenuSide.RightOf => FlyoutPlacementMode.RightEdgeAlignedBottom,
        _                    => FlyoutPlacementMode.TopEdgeAlignedLeft,
    };

    public void Hide() => Hide("api");

    private void Hide(string reason)
    {
        if (!_isVisible) return;
        _isVisible = false;
        DeckleShellTrayMenuSource.Log.Hidden();
        DeckleShellTrayMenuSource.Log.HiddenDetail(reason);
        _flyout.Hide();
        _carrier.Hide();
    }
}
