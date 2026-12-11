using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Projects.Views;

internal sealed partial class ProjectCard : UserControl
{
    private readonly ProjectsContext _context;
    private readonly IProjectCardCommands _commands;

    public ProjectCard(ProjectsContext context, IProjectCardCommands commands, ProjectEntry project)
    {
        _context = context;
        _commands = commands;
        ProjectId = project.Id;
        InitializeComponent();

        TrimmedTextToolTip.Attach(NameText);

        PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) VisualStateManager.GoToState(this, "Pressed", true);
        };
        PointerReleased += (_, _) => VisualStateManager.GoToState(this, "PointerOver", true);
        PointerEntered += (_, _) => VisualStateManager.GoToState(this, "PointerOver", true);
        PointerExited += (_, _) => VisualStateManager.GoToState(this, "Normal", true);
        PointerCanceled += (_, _) => VisualStateManager.GoToState(this, "Normal", true);
        PointerCaptureLost += (_, _) => VisualStateManager.GoToState(this, "Normal", true);
        Tapped += OnTapped;
        KeyDown += OnKeyDown;
        ContextRequested += OnContextRequested;

        CanDrag = true;
        DragStarting += (_, args) => ProjectDragData.Put(args.Data, ProjectId);

        MoreButton.Click += (_, _) => ShowMenu(MoreButton, null);
        MainAction.Invoked += () => _ = _context.RunMainActionAsync(ProjectId);

        Refresh();
    }

    public string ProjectId { get; }

    public Button More => MoreButton;

    public void Refresh()
    {
        if (_context.Store.Find(ProjectId) is not { } project) return;

        string name = project.DisplayName;
        NameText.Text = name;
        MetaText.Text = CardMeta.Text(_context.Workspace.Readings.Get(ProjectId));

        string more = ProjectsText.Format("Card_More_Format", name);
        ToolTipService.SetToolTip(MoreButton, more);
        AutomationProperties.SetName(MoreButton, more);
        AutomationProperties.SetName(this, name);
        AutomationProperties.SetHelpText(this, MetaText.Text);

        MainActionState? action = MainActionState.Of(_context.Workspace, project);
        MainAction.Visibility = action is null ? Visibility.Collapsed : Visibility.Visible;
        if (action is not null) MainAction.Apply(action);
    }

    public void ShowMenuForReview() => ShowMenu(MoreButton, null, constrainToWindow: true);

    private void ShowMenu(FrameworkElement anchor, Windows.Foundation.Point? at, bool constrainToWindow = false)
    {
        if (_context.Store.Find(ProjectId) is not { } project) return;
        MenuFlyout menu = ProjectCardMenu.Build(_context, project, _commands);
        if (constrainToWindow)
        {
            menu.ShouldConstrainToRootBounds = true;
            menu.MenuFlyoutPresenterStyle = (Style)Microsoft.UI.Xaml.Markup.XamlReader.Load(
                "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"MenuFlyoutPresenter\" "
                + "BasedOn=\"{StaticResource DefaultMenuFlyoutPresenterStyle}\">"
                + "<Setter Property=\"Background\" Value=\"{ThemeResource SolidBackgroundFillColorQuarternaryBrush}\" /></Style>");
        }
        if (at is { } position) menu.ShowAt(anchor, new FlyoutShowOptions { Position = position });
        else if (constrainToWindow) menu.ShowAt(anchor);
        else
        {
            menu.ShowAt(anchor, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight });
        }
    }

    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        args.Handled = true;
        if (args.TryGetPosition(this, out Windows.Foundation.Point position)) ShowMenu(this, position);
        else ShowMenu(MoreButton, null);
    }

    private void OnTapped(object sender, TappedRoutedEventArgs e)
    {
        if (IsWithin(e.OriginalSource, MoreButton) || IsWithin(e.OriginalSource, MainAction)) return;
        Open();
    }

    private void Open() => _context.Navigate(new ProjectsTarget.Project(ProjectId));

    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new CardPeer(this);

    private sealed class CardPeer(ProjectCard owner)
        : Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer(owner),
          Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider
    {
        protected override string GetClassNameCore() => nameof(ProjectCard);

        protected override Microsoft.UI.Xaml.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() =>
            Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.ListItem;

        protected override object? GetPatternCore(Microsoft.UI.Xaml.Automation.Peers.PatternInterface pattern) =>
            pattern == Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke ? this : base.GetPatternCore(pattern);

        public void Invoke() => owner.Open();
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, this)) return;
        if (e.Key is VirtualKey.Enter or VirtualKey.Space)
        {
            e.Handled = true;
            Open();
        }
    }

    private static bool IsWithin(object? source, DependencyObject ancestor)
    {
        for (DependencyObject? e = source as DependencyObject; e is not null; e = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(e))
            if (ReferenceEquals(e, ancestor)) return true;
        return false;
    }
}
