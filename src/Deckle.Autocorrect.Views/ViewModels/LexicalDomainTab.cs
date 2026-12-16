using System.Collections.Generic;
using Deckle.Localization;

namespace Deckle.Autocorrect.Views;

public sealed class LexicalDomainTab
{
    public string DomainId { get; }

    public string Label { get; }

    public IReadOnlyList<DomainLanguageRow> Languages { get; }

    public LexicalDomainTab(LexicalDomain domain, IReadOnlyList<DomainLanguageRow> languages)
    {
        DomainId = domain.Id;
        Label = Loc.GetFrom(
            AutocorrectSettingsModule.ResourceLibrary, $"{domain.ResourceKey}/Header");
        Languages = languages;
    }
}
