using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Hud;

public sealed partial class HudMessage : UserControl
{
    public HudMessage()
    {
        InitializeComponent();
    }

    internal Brush? TitleForeground => MessageTitle.Foreground;

    internal void Show(MessagePayload payload)
    {
        var entry = HudPalette.Resolve(payload.Kind);

        MessageTitle.Text    = payload.Title    ?? string.Empty;
        MessageSubtitle.Text = payload.Subtitle ?? string.Empty;

        if (Resources.TryGetValue(entry.BrushKey, out var obj) && obj is Brush brush)
            BadgeBackground.Background = brush;

        BadgeGlyph.Glyph = entry.Glyph;
    }
}
