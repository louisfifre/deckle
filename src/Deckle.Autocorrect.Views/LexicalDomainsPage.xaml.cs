using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Deckle.Autocorrect.Views;

public sealed partial class LexicalDomainsPage : Page
{
    public LexicalDomainsViewModel ViewModel { get; } = new();

    public LexicalDomainsPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        BuildDomainSelector();
        RefreshGate();
    }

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

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.Load();
        RefreshGate();
    }

    private void RefreshGate()
    {
        bool enabled = ViewModel.Enabled;
        DomainsSection.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        DisabledNotice.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
    }
}
