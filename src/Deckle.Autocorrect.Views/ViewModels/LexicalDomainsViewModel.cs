using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Deckle.Autocorrect.Views;

public sealed partial class LexicalDomainsViewModel : ObservableObject
{
    [ObservableProperty]
    public partial bool Enabled { get; set; }

    public ObservableCollection<LexicalDomainTab> Domains { get; } = new();

    [ObservableProperty]
    public partial LexicalDomainTab? SelectedDomain { get; set; }

    public LexicalDomainsViewModel()
    {
        BuildDomains();
        Load();
    }

    private void BuildDomains()
    {
        var settings = AutocorrectSettingsService.Instance.Current;
        IReadOnlySet<string> systemLanguages = SystemLanguages.Current;
        string dataDir = AutocorrectLexiconArtifacts.DataDirectory;

        foreach (LexicalDomain domain in LexicalDomain.Shipped)
        {
            IReadOnlyList<DomainPack> packs = DomainPack.InDomain(domain.Id);
            var manifests = packs
                .Select(pack => DomainPackManifest.TryLoad(dataDir, pack))
                .ToList();
            var languages = packs
                .Select((pack, index) => new DomainLanguageRow(
                    pack,
                    DomainActivation.IsActive(settings, pack, systemLanguages),
                    manifests[index],
                    OnLanguageToggled))
                .ToList();

            Domains.Add(new LexicalDomainTab(domain, languages));
        }
    }

    public void Load()
    {
        var settings = AutocorrectSettingsService.Instance.Current;
        IReadOnlySet<string> systemLanguages = SystemLanguages.Current;

        Enabled = settings.Enabled;

        foreach (LexicalDomainTab domain in Domains)
            foreach (DomainLanguageRow language in domain.Languages)
                language.Sync(DomainActivation.IsActive(settings, language.Pack, systemLanguages));
    }

    private static void OnLanguageToggled(DomainLanguageRow row, bool active)
        => AutocorrectSettingsService.Instance.SetDomainPackActive(row.PackId, active);
}
