using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Shell.TrayMenu;

public sealed partial class TrayMenuHost
{
    private void BuildItems()
    {
        _flyout.Items.Clear();
        _items.Clear();

        foreach (TrayMenuEntry entry in _entries)
        {
            MenuFlyoutItemBase item = entry switch
            {
                TrayMenuCommand command => CreateCommandItem(command),
                TrayToggle toggle => CreateToggleItem(toggle),
                TrayMenuSeparator => new MenuFlyoutSeparator(),
                _ => throw new ArgumentOutOfRangeException(
                    nameof(Entries), entry.GetType().Name, "Unknown tray menu entry."),
            };
            _flyout.Items.Add(item);
            _items.Add((entry, item));
        }

        ApplyNarrowPadding();
        DeckleShellTrayMenuSource.Log.FlyoutBuilt(_flyout.Items.Count);
    }

    private MenuFlyoutItem CreateCommandItem(TrayMenuCommand command)
    {
        var item = new MenuFlyoutItem { Text = command.Label() };
        item.Click += (_, _) =>
        {
            DeckleShellTrayMenuSource.Log.ItemClicked();
            DeckleShellTrayMenuSource.Log.ItemClickedDetail(command.Id);
            Hide($"item_click:{command.Id}");
            command.Invoke();
        };
        return item;
    }

    private TraySwitchMenuItem CreateToggleItem(TrayToggle toggle)
    {
        var item = new TraySwitchMenuItem { Text = toggle.Label };
        item.Click += (_, _) =>
        {
            DeckleShellTrayMenuSource.Log.ItemClicked();
            DeckleShellTrayMenuSource.Log.ItemClickedDetail(toggle.Id);
            Hide($"item_click:{toggle.Id}");
            toggle.Toggle();
        };
        return item;
    }

    private void SyncItems()
    {
        foreach (var (entry, item) in _items)
        {
            switch (entry)
            {
                case TrayToggle toggle when item is TraySwitchMenuItem switchItem:
                    switchItem.IsOn = toggle.IsOn();
                    break;
                case TrayMenuCommand command when item is MenuFlyoutItem menuItem:
                    menuItem.Text = command.Label();
                    break;
            }
        }
    }

    private void ApplyNarrowPadding()
    {
        if (!Application.Current.Resources.TryGetValue("MenuFlyoutItemThemePaddingNarrow", out var narrow)
            || narrow is not Thickness narrowPadding)
            return;

        foreach (var (_, item) in _items)
            if (item is MenuFlyoutItem menuItem)
                menuItem.Padding = narrowPadding;
    }
}
