using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;

namespace Deckle.Catalog;

public static class ThemedElement
{
    public static T Create<T>(string property, string brushKey) where T : FrameworkElement =>
        (T)XamlReader.Load(
            $"<{typeof(T).Name} xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" {property}=\"{{ThemeResource {brushKey}}}\" />");
}
