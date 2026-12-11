using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed partial class RunLineView : UserControl
{
    public RunLineView()
    {
        InitializeComponent();
        WarningIcon.Glyph = ProjectsGlyphs.Warning;
        ToolTipService.SetToolTip(Ring, ProjectsText.Get("Card_Running"));
        AutomationProperties.SetName(Ring, ProjectsText.Get("Card_Running"));
        AutomationProperties.SetAccessibilityView(WarningIcon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);

        TrimmedTextToolTip.Attach(LineText);

        TerminalIcon.Glyph = ProjectsGlyphs.OpenInNew;
        string show = ProjectsText.Get("Pinned_ShowTerminal");
        ToolTipService.SetToolTip(TerminalButton, show);
        AutomationProperties.SetName(TerminalButton, show);
    }

    public event Action? ShowTerminalRequested;

    public void SetShowTerminal(bool visible)
    {
        bool hadFocus = !visible && TerminalButton.Visibility == Visibility.Visible
            && TerminalButton.FocusState != FocusState.Unfocused;
        TerminalButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (hadFocus) KeyboardFocus.HandToOwner(this);
    }

    private void OnTerminalClick(object sender, RoutedEventArgs e) => ShowTerminalRequested?.Invoke();

    public string Text => LineText.Text;

    public RunLineKind? Kind { get; private set; }

    private bool _applied;

    public void Apply(RunLine? line)
    {
        RunLineKind? before = Kind;
        Kind = line?.Kind;
        LineText.Text = line?.Text ?? "";

        bool running = line?.Kind == RunLineKind.Running;
        Ring.IsActive = running;
        Ring.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        WarningIcon.Visibility = line?.Kind == RunLineKind.Failure ? Visibility.Visible : Visibility.Collapsed;

        bool hasNote = !string.IsNullOrEmpty(line?.Note);
        NoteText.Text = line?.Note ?? "";
        NoteText.Visibility = hasNote ? Visibility.Visible : Visibility.Collapsed;

        if (_applied && line is not null && Kind != before)
        {
            Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(LineText)?.RaiseNotificationEvent(
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationKind.ActionCompleted,
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationProcessing.MostRecent,
                line.Text,
                "ProjectsRunLine");
        }
        _applied = true;
    }
}
