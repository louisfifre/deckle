using System;
using Deckle.Catalog;
using Deckle.Localization;

namespace Deckle.Autocorrect.Views;

public static class AutocorrectSettingsModule
{
    public const string ResourceLibrary = "Deckle.Autocorrect.Views";

    public const string PageTag = "Deckle.Autocorrect.Views.AutocorrectPage, Deckle.Autocorrect.Views";

    public const string AppsEnrolledPageTag =
        "Deckle.Autocorrect.Views.AppsEnrolledPage, Deckle.Autocorrect.Views";

    private const string ModuleId = "autocorrect";

    public const string LexiconPageTag = "Deckle.Settings.LexiconPage, Deckle.Settings";

    public static bool ParagraphCorrectionPresent { get; set; }

    public static Func<ParagraphCorrectionSetup>? ParagraphCorrectionSetup { get; set; }

    public static string ParagraphCorrectionModel { get; set; } = "";

    public static string? ParagraphCorrectionSetupPageTag { get; set; }

    public static event Action? ParagraphCorrectionSetupChanged;

    public static void RaiseParagraphCorrectionSetupChanged() =>
        ParagraphCorrectionSetupChanged?.Invoke();

    public static SettingsModuleDescriptor Describe(int order) => new()
    {
        Id = ModuleId,
        PageTag = PageTag,
        OwningAssembly = ResourceLibrary,
        Glyph = Glyphs.Autocorrect,
        Order = order,
    };

    public static SettingsModuleDescriptor DescribeAppsEnrolled(int order) => new()
    {
        Id = "autocorrect-apps",
        ParentId = ModuleId,
        PageTag = AppsEnrolledPageTag,
        OwningAssembly = ResourceLibrary,
        LabelKey = "SettingsModuleNavLabel_AppsEnrolled",
        Glyph = Glyphs.Autocorrect,
        Order = order,
    };
}
