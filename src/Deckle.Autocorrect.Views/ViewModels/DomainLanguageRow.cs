using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Localization;

namespace Deckle.Autocorrect.Views;

public sealed partial class DomainLanguageRow : ObservableObject
{
    private readonly Action<DomainLanguageRow, bool> _onToggled;

    private bool _syncing;

    public string PackId { get; }

    public DomainPack Pack { get; }

    public string Label { get; }

    [ObservableProperty]
    public partial bool Active { get; set; }

    public DomainLanguageRow(
        DomainPack pack,
        bool active,
        DomainPackManifest? manifest,
        Action<DomainLanguageRow, bool> onToggled)
    {
        Pack = pack;
        PackId = pack.Id;

        string languageName = ResolveLanguageName(pack.Language);
        Label = manifest is null
            ? languageName
            : string.Format(
                CultureInfo.CurrentCulture,
                Loc.GetFrom(
                    AutocorrectSettingsModule.ResourceLibrary,
                    "LexicalDomainsPage_LanguageRow_Format"),
                languageName,
                manifest.ShippedForms);

        _onToggled = onToggled;
        Sync(active);
    }

    internal void Sync(bool active)
    {
        _syncing = true;
        Active = active;
        _syncing = false;
    }

    private static string ResolveLanguageName(string tag)
    {
        try
        {
            return CultureInfo.GetCultureInfo(tag).DisplayName;
        }
        catch (CultureNotFoundException)
        {
            return tag;
        }
    }

    partial void OnActiveChanged(bool value)
    {
        if (_syncing) return;
        _onToggled(this, value);
    }
}
