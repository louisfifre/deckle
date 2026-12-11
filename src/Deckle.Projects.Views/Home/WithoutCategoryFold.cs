using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Projects.Views;

// An expanded Expander keeps an empty content area under its header and gives its content only the width it asks.
internal sealed class WithoutCategoryFold : UserControl
{
    private readonly ProjectsContext _context;
    private readonly Button _toggle;
    private readonly FontIcon _chevron;
    private readonly SectionHeaderLabel _label = new();
    private readonly TextBlock _hint;
    private readonly StackPanel _body;

    private bool _folds = true;

    public WithoutCategoryFold(ProjectsContext context, IProjectCardCommands commands, IReadOnlyList<ProjectEntry> projects)
    {
        _context = context;

        _chevron = new FontIcon { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        _toggle = new Button
        {
            Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { _label, _chevron },
            },
            Padding = new Thickness(0, 4, 8, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        _toggle.Click += (_, _) => IsOpen = !IsOpen;

        Cards = new ProjectGrid(context, commands);

        _hint = Themed.Text("TextFillColorSecondaryBrush", "CaptionTextBlockStyle");
        _hint.Text = ProjectsText.Get("Home_WithoutCategoryHint");
        _hint.VerticalAlignment = VerticalAlignment.Center;
        _body = new StackPanel { Spacing = 12, Children = { _hint, Cards } };

        var panel = new StackPanel
        {
            Spacing = 12,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Children = { _toggle, _body },
        };
        FrameworkElement dropTarget = CategoryDropTarget.Attach(panel, () => ProjectsText.Get("Home_WithoutCategory"), projectId => context.Store.Find(projectId)?.CategoryId is null, projectId =>
        {
            if (context.Store.Find(projectId)?.CategoryId is not null) commands.Move(projectId, null);
        });

        Content = dropTarget;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Update(projects);
    }

    public ProjectGrid Cards { get; }

    public bool IsOpen
    {
        get => _context.WithoutCategoryOpen;
        set
        {
            _context.WithoutCategoryOpen = value;
            Apply();
        }
    }

    public bool Folds
    {
        get => _folds;
        set
        {
            _folds = value;
            Apply();
        }
    }

    public void Update(IReadOnlyList<ProjectEntry> projects)
    {
        _label.Set(ProjectsText.Get("Home_WithoutCategory"), projects.Count);
        AutomationProperties.SetName(_toggle, ProjectsText.Format("Home_WithoutCategoryToggle_Format", projects.Count));
        Cards.SetProjects(projects, ProjectsText.Get("Home_WithoutCategory"), Cards.ShowAll);
        Apply();
    }

    private void Apply()
    {
        _toggle.Visibility = _folds ? Visibility.Visible : Visibility.Collapsed;
        _hint.Visibility = _folds ? Visibility.Visible : Visibility.Collapsed;
        if (!_folds)
        {
            _body.Visibility = Visibility.Visible;
            return;
        }

        bool open = IsOpen;
        _chevron.Glyph = open ? ProjectsGlyphs.ChevronUp : ProjectsGlyphs.ChevronDown;
        AutomationProperties.SetItemStatus(_toggle, ProjectsText.Get(open ? "Home_WithoutCategory_Expanded" : "Home_WithoutCategory_Collapsed"));
        _body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
    }
}
