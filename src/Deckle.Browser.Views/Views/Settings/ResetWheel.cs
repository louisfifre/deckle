using Deckle.Catalog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

internal static class ResetWheel
{
    public static Button Create(FrameworkElement card, string tooltip, Action reset)
    {
        var wheel = new Button
        {
            Style = Application.Current.Resources["SubtleButtonStyle"] as Style,
            Width = 32,
            Height = 32,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0,
            IsEnabled = false,
            Content = new FontIcon { Glyph = Glyphs.Reset, FontSize = 14 },
        };
        Label(wheel, tooltip);
        wheel.Click += (_, _) => reset();

        bool pointerOver = false, focused = false;
        void Update() => wheel.Opacity = pointerOver || focused ? 1 : 0;
        card.PointerEntered += (_, _) => { pointerOver = true; Update(); };
        card.PointerExited += (_, _) => { pointerOver = false; Update(); };
        wheel.GotFocus += (_, _) => { focused = true; Update(); };
        wheel.LostFocus += (_, _) => { focused = false; Update(); };
        return wheel;
    }

    public static void Label(Button wheel, string tooltip)
    {
        ToolTipService.SetToolTip(wheel, tooltip);
        AutomationProperties.SetName(wheel, tooltip);
    }
}
