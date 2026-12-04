using Deckle.Catalog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

// The reset of one value, in the form every Deckle card draws it: a subtle 32 px
// wheel at the card's trailing edge, invisible at rest, shown while the card is
// under the pointer or the wheel has the keyboard focus, and enabled only while
// the value differs from its default. An icon alone: its tooltip is also its
// accessible name, and says what it resets to.
internal static class ResetWheel
{
    /// <summary>Makes the wheel for a card. The caller adds it to the card's content,
    /// sets <see cref="Control.IsEnabled"/> from "the value differs", and gives the
    /// tooltip when the default is known.</summary>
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

    /// <summary>Gives the wheel its tooltip, which is also its accessible name.</summary>
    public static void Label(Button wheel, string tooltip)
    {
        ToolTipService.SetToolTip(wheel, tooltip);
        AutomationProperties.SetName(wheel, tooltip);
    }
}
