using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Projects.Views;

internal sealed partial class CategoryRow : UserControl
{
    private readonly ProjectsContext _context;

    public CategoryRow(ProjectsContext context, ProjectEntry project)
    {
        _context = context;
        ProjectId = project.Id;
        InitializeComponent();

        TrimmedTextToolTip.Attach(NameText);
        ToolTipService.SetToolTip(Grip, ProjectsText.Get("Category_Grip"));

        AddHandler(PointerPressedEvent, new PointerEventHandler(OnPointerPressed), handledEventsToo: true);

        PointerEntered += (_, _) => GoTo("PointerOver");
        PointerExited += (_, _) => GoTo("Normal");
        AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => GoTo("Pressed")), handledEventsToo: true);
        AddHandler(PointerReleasedEvent, new PointerEventHandler((_, _) => GoTo("PointerOver")), handledEventsToo: true);
        AddHandler(PointerCanceledEvent, new PointerEventHandler((_, _) => GoTo("Normal")), handledEventsToo: true);
        AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, _) => GoTo("Normal")), handledEventsToo: true);

        MainAction.Invoked += () => _ = _context.RunMainActionAsync(ProjectId);

        Refresh();
    }

    public string ProjectId { get; }

    public bool GripPressed { get; private set; }

    public FrameworkElement GripElement => Grip;

    public MainActionButton Action => MainAction;

    public void Refresh()
    {
        if (_context.Store.Find(ProjectId) is not { } project) return;

        string name = project.DisplayName;
        NameText.Text = name;
        PathText.Text = project.Path;
        ToolTipService.SetToolTip(PathText, project.Path);
        MetaText.Text = CardMeta.Text(_context.Workspace.Readings.Get(ProjectId));

        AutomationProperties.SetName(this, name);
        AutomationProperties.SetHelpText(this, MetaText.Text);

        MainActionState? action = MainActionState.Of(_context.Workspace, project);
        MainAction.Visibility = action is null ? Visibility.Collapsed : Visibility.Visible;
        if (action is not null) MainAction.Apply(action);
    }

    private void GoTo(string state) => VisualStateManager.GoToState(this, state, true);

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e) =>
        GripPressed = IsWithin(e.OriginalSource, Grip);

    private static bool IsWithin(object? source, DependencyObject ancestor)
    {
        for (DependencyObject? e = source as DependencyObject; e is not null; e = VisualTreeHelper.GetParent(e))
            if (ReferenceEquals(e, ancestor)) return true;
        return false;
    }
}
