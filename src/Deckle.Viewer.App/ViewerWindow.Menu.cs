using Deckle.Localization;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Foundation;

namespace Deckle.Viewer.App;

// The one menu: every action of the viewer, each with its shortcut, opened by
// a right click where the pointer is, or by M in the middle of the window.
internal sealed partial class ViewerWindow
{
    private MenuFlyout? _menu;
    private MenuFlyoutItem? _fullScreenItem;

    private MenuFlyout Menu()
    {
        if (_menu is not null) return _menu;
        _menu = new MenuFlyout();
        Add("Menu_Previous", Loc.Get("Key_Left"), () => Step(-1));
        Add("Menu_Next", Loc.Get("Key_Right"), () => Step(1));
        _menu.Items.Add(new MenuFlyoutSeparator());
        Add("Menu_ZoomIn", "+", () => ZoomCentre(ZoomStep));
        Add("Menu_ZoomOut", "-", () => ZoomCentre(1 / ZoomStep));
        Add("Menu_Fit", "0", Fit);
        _fullScreenItem = Add("Menu_FullScreen", "F", ToggleFullScreen);
        _menu.Items.Add(new MenuFlyoutSeparator());
        Add("Menu_OpenWith", "O", OpenWith);
        Add("Menu_Close", Loc.Get("Key_Escape"), Close);
        UpdateMenuWords();
        return _menu;

        MenuFlyoutItem Add(string key, string shortcut, Action act)
        {
            var item = new MenuFlyoutItem { Text = Loc.Get(key), KeyboardAcceleratorTextOverride = shortcut };
            item.Click += (_, _) => act();
            _menu.Items.Add(item);
            return item;
        }
    }

    private void UpdateMenuWords()
    {
        if (_fullScreenItem is not null)
            _fullScreenItem.Text = Loc.Get(_fullScreen ? "Menu_ExitFullScreen" : "Menu_FullScreen");
    }

    private void ShowMenu(Point? at)
    {
        Point position = at ?? new Point(_root.ActualWidth / 2, _root.ActualHeight / 2);
        Menu().ShowAt(_root, new FlyoutShowOptions { Position = position });
    }
}
