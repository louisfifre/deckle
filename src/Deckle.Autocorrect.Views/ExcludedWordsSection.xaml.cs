using Deckle.Catalog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Deckle.Autocorrect.Views;

// The excluded words, a section of the Lexicon page: an exclusion holds against
// every domain and every app at once. It reloads each time it enters the tree,
// since the master switch is also flipped from the tray and the Autocorrect
// page, and it hides whole while the master is off (mask-never-grey).
public sealed partial class ExcludedWordsSection : UserControl
{
    public static LexiconContribution Contribution(int order) =>
        new("autocorrect-exclusions", order, () => new ExcludedWordsSection());

    public AutocorrectViewModel ViewModel { get; } = new();

    public ExcludedWordsSection()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            ViewModel.Load();
            Visibility = ViewModel.Enabled ? Visibility.Visible : Visibility.Collapsed;
        };
    }

    // Enter excludes what is in the box, the gesture the keyboard expects from
    // a field with an adjacent add button. The command owns the empty case.
    private void ExclusionBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        ViewModel.ExcludeWordCommand.Execute(null);
    }
}
