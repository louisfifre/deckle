using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Deckle.Projects.Views;

internal sealed partial class ProjectPage
{
    private string? _crumbKey;

    private void ConfigureHeader()
    {
        NameEditor.TextStyle = (Style)Application.Current.Resources["TitleTextBlockStyle"];
        NameEditor.HintText = ProjectsText.Get("Project_RenameHint");
        NameEditor.Committed += OnNameCommitted;

        TrimmedTextToolTip.Attach(PathText);

        ScriptMenuIcon.Glyph = ProjectsGlyphs.Apps;
        ScriptMenuLabel.Text = ProjectsText.Get("Project_OpenScriptMenu");
        MainIcon.Glyph = ProjectsGlyphs.Play;
        ShowTerminalIcon.Glyph = ProjectsGlyphs.OpenInNew;
        ShowTerminalLabel.Text = ProjectsText.Get("Pinned_ShowTerminal");
        MainLine.ShowTerminalRequested += () =>
        {
            if (Project?.MainAction is { } main) ShowTerminal(main.Action);
        };
    }

    private void ApplyHeader(ProjectEntry project, bool missing)
    {
        if (!NameEditor.IsEditing) NameEditor.Text = project.DisplayName;
        PathText.Text = project.Path;
        ApplyBreadcrumb(project);
        ApplyHeaderAction(project, missing);
    }

    private void ApplyBreadcrumb(ProjectEntry project)
    {
        string? categoryName = project.CategoryId is { } id ? _context.Store.FindCategory(id)?.Name : null;
        string key = $"{project.CategoryId}|{categoryName}";
        if (key == _crumbKey) return;
        _crumbKey = key;
        BreadcrumbHost.Content = Breadcrumb.ForProjectPage(_context, project);
    }

    private void OnNameCommitted(string typed)
    {
        ProjectEntry? renamed = _context.Store.RenameProject(_projectId, string.IsNullOrWhiteSpace(typed) ? null : typed);
        if (renamed is not null) NameEditor.Text = renamed.DisplayName;
    }

    private void ApplyHeaderAction(ProjectEntry project, bool missing)
    {
        bool hasMenu = !missing && HasScriptMenu(project);
        ScriptMenuButton.Visibility = hasMenu ? Visibility.Visible : Visibility.Collapsed;
        ScriptMenuButton.IsEnabled = _context.Workspace.Shell is not null;

        PinnedAction? main = project.MainAction;
        if (!hasMenu || main is null)
        {
            MainButton.Visibility = Visibility.Collapsed;
            ShowTerminalButton.Visibility = Visibility.Collapsed;
            MainLine.Visibility = Visibility.Collapsed;
            return;
        }

        HeaderActionState state = ActionStates.ForHeader(
            main,
            _context.Workspace.Board.ActiveRun(_projectId),
            _context.Workspace.Board.LastResult(_projectId, main.Action),
            CanStartAnAction(project, missing),
            _context.Workspace.Clock.GetUtcNow());

        bool showTerminal = state.Button == ActionButtonMode.ShowTerminal;

        bool mainHadFocus = HasFocus(MainButton);
        bool terminalHadFocus = HasFocus(ShowTerminalButton);

        MainLabel.Text = state.Label;
        MainButton.IsEnabled = state.ButtonEnabled;
        MainButton.Visibility = showTerminal ? Visibility.Collapsed : Visibility.Visible;
        ShowTerminalButton.Visibility = showTerminal ? Visibility.Visible : Visibility.Collapsed;

        if (showTerminal && mainHadFocus) ShowTerminalButton.Focus(FocusState.Programmatic);
        else if (!showTerminal && terminalHadFocus) MainButton.Focus(FocusState.Programmatic);

        else if (!showTerminal && mainHadFocus && !state.ButtonEnabled && ScriptMenuButton is { IsEnabled: true, Visibility: Visibility.Visible })
            ScriptMenuButton.Focus(FocusState.Programmatic);

        MainLine.Apply(state.Line);
        MainLine.SetShowTerminal(
            !showTerminal && _context.Workspace.Board.ActiveRun(_projectId) is null
            && TerminalIsOpen(main.Action));
        MainLine.Visibility = state.Line is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private bool HasFocus(Control control) =>
        XamlRoot is { } root && ReferenceEquals(FocusManager.GetFocusedElement(root), control);

    private void OnScriptMenuClick(object sender, RoutedEventArgs e)
    {
        if (Project is { } project) _context.Workspace.Opener.OpenScriptMenu(project.Path);
    }

    private void OnMainClick(object sender, RoutedEventArgs e) =>
        _ = StartAsync(() => _context.Workspace.StartMainActionAsync(_projectId));

    private void OnShowMainTerminalClick(object sender, RoutedEventArgs e)
    {
        if (Project?.MainAction is { } main) ShowTerminal(main.Action);
    }
}
