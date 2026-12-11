using System.Collections.Generic;
using Deckle.Catalog;

namespace Deckle.Autocorrect.Views;

public partial class AutocorrectViewModel
{
    public IReadOnlyList<SettingDescriptor> AutocorrectSettingsManifest =>
    [
        Setting.Toggle("AutocorrectPage_MasterCard",
            () => Enabled,
            value => Enabled = value,
            defaultValue: () => AutocorrectSettings.CreateDefault(SystemLanguages.Current).Enabled),
    ];

    public IReadOnlyList<SettingDescriptor> ParagraphCorrectionManifest =>
    [
        Setting.Toggle("AutocorrectPage_ParagraphCard",
            () => ParagraphCorrection,
            value => ParagraphCorrection = value,
            defaultValue: () => new AutocorrectSettings().ParagraphCorrection),
    ];
}
