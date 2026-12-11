using Deckle.Catalog;

namespace Deckle.Hud;

internal static class HudPalette
{
    internal readonly record struct Entry(string BrushKey, string Glyph);

    internal static Entry Resolve(MessageKind kind) => kind switch
    {
        MessageKind.Success       => new("BadgeSuccessBrush",  Glyphs.Badge.Success),
        MessageKind.Critical      => new("BadgeCriticalBrush", Glyphs.Badge.Critical),
        MessageKind.Warning       => new("BadgeWarningBrush",  Glyphs.Badge.Warning),
        MessageKind.Informational => new("BadgeInfoBrush",     Glyphs.Badge.Info),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
