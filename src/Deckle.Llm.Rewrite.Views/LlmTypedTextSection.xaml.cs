using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

// ─── Autocorrect section of LlmPage: "Rewrite typed text" ──────────────────
//
// The switch of Autocorrect's paragraph correction, shown here beside
// "Rewrite dictations" so each kind of text has its own switch on the
// Rewriting page (Louis, 2026-12-09). The setting stays Autocorrect's: the
// host reads and writes it (LlmSettingsModule.TypedTextRewrite), and the
// Autocorrect page shows the same switch. The description names what does the
// work, the Ollama provider (by the name the person gave it) and the pinned
// model (ParagraphRewrite), since no profile applies here.
public sealed partial class LlmTypedTextSection : UserControl
{
    private const string Module = "Deckle.Llm.Rewrite.Views";

    private bool _loading;

    public LlmTypedTextSection()
    {
        InitializeComponent();
    }

    public void Reload()
    {
        TypedTextRewriteSetting? setting = LlmSettingsModule.TypedTextRewrite;
        Visibility = setting is null ? Visibility.Collapsed : Visibility.Visible;
        if (setting is null) return;

        string provider = LlmSettingsService.Instance.Current.Providers
            .Find(p => p.Id == ParagraphRewrite.ProviderId)?.Name ?? ParagraphRewrite.ProviderId;
        EnableCard.Description = string.Format(
            Loc.GetFrom(Module, "LlmTypedTextEnableCard_Description_Format"), ParagraphRewrite.Model, provider);

        _loading = true;
        EnableToggle.IsOn = setting.Read();
        _loading = false;
    }

    private void EnableToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || LlmSettingsModule.TypedTextRewrite is not { } setting) return;
        if (setting.Read() == EnableToggle.IsOn) return;
        setting.Write(EnableToggle.IsOn);
    }
}
