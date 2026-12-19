using Deckle.Core;

namespace Deckle.Catalog;

internal static class IconSymbolGlyphs
{
    public static string Of(IconSymbol symbol) => symbol switch
    {
        IconSymbol.Photos => "",
        IconSymbol.Documents => "",
        IconSymbol.Code => "",
        IconSymbol.Music => "",
        IconSymbol.Videos => "",
        IconSymbol.Downloads => "",
        IconSymbol.Archive => "",
        IconSymbol.Work => "",
        IconSymbol.Home => "",
        IconSymbol.People => "",
        IconSymbol.Favorite => "",
        IconSymbol.Instructions => "",
        IconSymbol.Intelligence => "",
        IconSymbol.Terminal => "",
        IconSymbol.Settings => "",
        IconSymbol.Web => "",
        IconSymbol.Test => "",
        IconSymbol.Important => "",
        IconSymbol.Flag => "",
        IconSymbol.Tag => "",
        IconSymbol.Idea => "",
        IconSymbol.Private => "",
        IconSymbol.Cloud => "",
        _ =>"",
    };
}
