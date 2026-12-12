using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace Deckle.Llm.Rewrite.Views;

// ── bool → Visibility ────────────────────────────────────────────────────────
//
// Drives the mask-not-grey gating of the Rewriting page's parts (a profile's
// generation hints, a provider's address and key): what does not apply
// collapses out of the layout instead of greying.
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => value is Visibility.Visible;
}
