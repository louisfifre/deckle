using System.Linq;
using Deckle.Catalog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Autocorrect.Views;

// The lexical domains, a section of the Lexicon page. It reloads each time it
// enters the tree, since the master switch is flipped from the tray and the
// Autocorrect page and a language row's default follows the settings file. With
// autocorrect off no domain reaches the corrector, so the section hides whole
// (mask-never-grey).
public sealed partial class LexicalDomainsSection : UserControl
{
    public static LexiconContribution Contribution(int order) =>
        new("autocorrect-domains", order, () => new LexicalDomainsSection());

    public LexicalDomainsViewModel ViewModel { get; } = new();

    public LexicalDomainsSection()
    {
        InitializeComponent();
        BuildDomainSelector();
        Loaded += (_, _) =>
        {
            ViewModel.Load();
            Visibility = ViewModel.Enabled ? Visibility.Visible : Visibility.Collapsed;
        };
    }

    // SelectorBar has no ItemsSource, so the tabs are built here from the
    // catalogue. The first is selected on load: with the control's
    // selection-follows-focus behaviour, a bar with nothing selected would leave
    // the rows empty. The bar owns the selection, so this is also what gives the
    // ViewModel its first SelectedDomain.
    private void BuildDomainSelector()
    {
        foreach (LexicalDomainTab domain in ViewModel.Domains)
            DomainSelector.Items.Add(new SelectorBarItem { Text = domain.Label, Tag = domain });

        DomainSelector.SelectedItem = DomainSelector.Items.FirstOrDefault();

        if (ViewModel.Domains.Count == 1)
        {
            DomainSelector.Visibility = Visibility.Collapsed;
            DomainTitle.Text = ViewModel.Domains[0].Label;
            DomainTitle.Visibility = Visibility.Visible;
        }
    }

    private void OnDomainChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
        => ViewModel.SelectedDomain = sender.SelectedItem?.Tag as LexicalDomainTab;
}
