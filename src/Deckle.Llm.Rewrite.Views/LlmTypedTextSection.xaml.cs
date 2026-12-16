using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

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
