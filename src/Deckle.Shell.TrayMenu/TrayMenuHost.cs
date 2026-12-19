using System;
using System.Collections.Generic;
using Deckle.Core;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Shell.TrayMenu;

public sealed partial class TrayMenuHost : IDisposable
{
    private const long ReopenGuardMs = 250;

    private readonly TrayCarrierWindow _carrier;
    private readonly MenuFlyout _flyout;
    private readonly string _windowName;
    private readonly List<(TrayMenuEntry Entry, MenuFlyoutItemBase Item)> _items = new();

    private IReadOnlyList<TrayMenuEntry> _entries = Array.Empty<TrayMenuEntry>();
    private bool _isVisible;
    private bool _disposed;
    private long _lastDismissTick;

    public IReadOnlyList<TrayMenuEntry> Entries
    {
        get => _entries;
        set
        {
            _entries = value ?? Array.Empty<TrayMenuEntry>();
            BuildItems();
        }
    }

    public Func<NativeMethods.RECT?>? GetIconRect { get; set; }

    public IntPtr AnchorHwnd => _carrier.Hwnd;

    public Microsoft.UI.Xaml.XamlRoot? AnchorXamlRoot => _carrier.Frame.XamlRoot;

    public TrayMenuHost(IntPtr ownerHwnd, string windowName)
    {
        _windowName = windowName;
        _carrier = new TrayCarrierWindow(ownerHwnd, windowName);
        _carrier.Deactivated += OnCarrierDeactivated;

        _flyout = new MenuFlyout
        {
            AreOpenCloseAnimationsEnabled = false,
        };
        _flyout.Closed += OnFlyoutClosed;

        DeckleShellTrayMenuSource.Log.HostConstructed();
        DeckleShellTrayMenuSource.Log.HostConstructedDetail(ownerHwnd.ToInt64());
    }

    private void OnCarrierDeactivated()
    {
        if (!_isVisible) return;
        _lastDismissTick = Environment.TickCount64;
        Hide("deactivated");
    }

    private void OnFlyoutClosed(object? sender, object e)
    {
        DeckleShellTrayMenuSource.Log.FlyoutClosed(_isVisible);
        if (!_isVisible) return;
        _lastDismissTick = Environment.TickCount64;
        Hide("flyout_closed");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _carrier.Deactivated -= OnCarrierDeactivated;
        _flyout.Closed -= OnFlyoutClosed;
        _carrier.Dispose();

        DeckleShellTrayMenuSource.Log.Disposed();
    }
}
