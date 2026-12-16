namespace Deckle.Core;

public readonly record struct IconChoice(IconSymbol Symbol, IconTint Tint, bool HasBackground)
{
    public static IconChoice Default => default;
}
