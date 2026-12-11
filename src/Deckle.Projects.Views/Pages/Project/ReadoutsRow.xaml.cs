using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Projects.Views;

internal sealed record ReadoutsModel(
    string Version,
    VersionReading? VersionDetail,
    string Uncommitted,
    string Agent,
    string? AgentTooltip,
    string? GitNote = null);

internal sealed partial class ReadoutsRow : UserControl
{
    private VersionReading? _detail;
    private Flyout? _flyout;

    public ReadoutsRow()
    {
        InitializeComponent();
        VersionLabel.Text = ProjectsText.Get("Project_Version");
        UncommittedLabel.Text = ProjectsText.Get("Project_Uncommitted");
        AgentLabel.Text = ProjectsText.Get("Project_AgentReads");
        InfoIcon.Glyph = ProjectsGlyphs.Info;
    }

    public string VersionText => VersionValue.Text;

    public string UncommittedText => UncommittedValue.Text;

    public string AgentText => AgentValue.Text;

    public string GitNoteText => GitNote.Text;

    public bool InfoIsShown => InfoButton.Visibility == Visibility.Visible;

    public bool FlyoutIsOpen => _flyout?.IsOpen ?? false;

    public void Apply(ReadoutsModel model)
    {
        VersionValue.Text = model.Version;
        UncommittedValue.Text = model.Uncommitted;
        AgentValue.Text = model.Agent;
        ToolTipService.SetToolTip(AgentValue, model.AgentTooltip);
        GitNote.Text = model.GitNote ?? "";
        GitNote.Visibility = model.GitNote is null ? Visibility.Collapsed : Visibility.Visible;

        _detail = model.VersionDetail;
        bool info = _detail is not null;
        InfoButton.Visibility = info ? Visibility.Visible : Visibility.Collapsed;
        if (info)
        {
            string heading = VersionsFlyout.HeadingFor(_detail!);
            ToolTipService.SetToolTip(InfoButton, heading);
            AutomationProperties.SetName(InfoButton, heading);
            AutomationProperties.SetHelpText(InfoButton, ProjectsText.Get("Project_VersionInfo"));
        }
        else
        {
            _flyout?.Hide();
        }
    }

    public void OpenVersions(bool constrainToWindow = false)
    {
        if (_detail is null) return;
        _flyout?.Hide();
        _flyout = VersionsFlyout.Build(_detail);
        if (constrainToWindow)
        {
            _flyout.ShouldConstrainToRootBounds = true;
            _flyout.FlyoutPresenterStyle = (Style)Microsoft.UI.Xaml.Markup.XamlReader.Load(
                "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"FlyoutPresenter\" "
                + "BasedOn=\"{StaticResource DefaultFlyoutPresenterStyle}\">"
                + "<Setter Property=\"Background\" Value=\"{ThemeResource SolidBackgroundFillColorQuarternaryBrush}\" /></Style>");
        }
        if (constrainToWindow)
        {
            _flyout.Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft;
            _flyout.ShowAt(VersionFact);
        }
        else _flyout.ShowAt(VersionFact, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft });
    }

    public void CloseVersions() => _flyout?.Hide();

    private void OnInfoClick(object sender, RoutedEventArgs e) => OpenVersions();
}
