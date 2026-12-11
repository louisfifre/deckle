using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Deckle.Projects.Views;

internal static class Themed
{
    private const string Namespace = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    public static TextBlock Text(string foregroundKey, string? styleKey = null)
    {
        string style = styleKey is null ? "" : $" Style=\"{{StaticResource {styleKey}}}\"";
        return (TextBlock)XamlReader.Load(
            $"<TextBlock xmlns=\"{Namespace}\"{style} Foreground=\"{{ThemeResource {foregroundKey}}}\" />");
    }

    public static FontIcon Icon(string glyph, double size, string foregroundKey) =>
        (FontIcon)XamlReader.Load(
            $"<FontIcon xmlns=\"{Namespace}\" Glyph=\"{glyph}\" FontSize=\"{size}\" Foreground=\"{{ThemeResource {foregroundKey}}}\" />");

    public static Button SubtleButton(string foregroundKey) =>
        (Button)XamlReader.Load(
            $"<Button xmlns=\"{Namespace}\" Style=\"{{StaticResource SubtleButtonStyle}}\" Foreground=\"{{ThemeResource {foregroundKey}}}\" />");
}
