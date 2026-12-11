using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed record PinnedCardModel(
    ActionRef Action, string Title, string Detail, PinnedCardState State, bool TerminalOpen = false);

internal sealed partial class PinnedActionCard : UserControl
{
    private ActionButtonMode _mode;

    public PinnedActionCard(ActionRef action)
    {
        Action = action;
        InitializeComponent();
        Line.ShowTerminalRequested += () => ShowTerminalRequested?.Invoke(Action);
    }

    public ActionRef Action { get; }

    public event Action<ActionRef>? RunRequested;

    public event Action<ActionRef>? ShowTerminalRequested;

    public Button Button => ActionButton;

    public string StateText => Line.Text;

    public RunLineKind? StateKind => Line.Kind;

    public string LabelText => TitleText.Text;

    public bool ButtonIsEnabled => ActionButton.IsEnabled;

    public string ButtonText => ActionLabel.Text;

    public void Apply(PinnedCardModel model)
    {
        TitleText.Text = model.Title;
        DetailText.Text = model.Detail;
        Line.Apply(model.State.Line);
        Line.SetShowTerminal(model.TerminalOpen);

        _mode = model.State.Button;
        bool show = _mode == ActionButtonMode.ShowTerminal;
        ActionIcon.Glyph = show ? ProjectsGlyphs.OpenInNew : ProjectsGlyphs.Play;
        ActionLabel.Text = ProjectsText.Get(show ? "Pinned_ShowTerminal" : "Pinned_Run");
        ActionButton.IsEnabled = model.State.ButtonEnabled;

        AutomationProperties.SetName(
            ActionButton,
            ProjectsText.Format(show ? "Pinned_ShowTerminalNamed_Format" : "Pinned_RunNamed_Format", model.Title));
        AutomationProperties.SetName(this, model.Title);
        AutomationProperties.SetHelpText(this, model.State.Line.Text);
    }

    private void OnActionClick(object sender, RoutedEventArgs e)
    {
        if (_mode == ActionButtonMode.ShowTerminal) ShowTerminalRequested?.Invoke(Action);
        else RunRequested?.Invoke(Action);
    }
}
