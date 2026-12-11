using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed class CategoryHeader : UserControl
{
    private readonly Button _open;
    private readonly SectionHeaderLabel _label = new();
    private readonly InlineNameEditor _editor;
    private string _name;

    public CategoryHeader(ProjectCategory category, int count, Action open)
    {
        _name = category.Name;

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                _label,
                new FontIcon { Glyph = ProjectsGlyphs.ChevronRight, FontSize = 12, VerticalAlignment = VerticalAlignment.Center },
            },
        };
        _open = new Button
        {
            Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
            Content = content,
            Padding = new Thickness(0, 4, 8, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        _open.Click += (_, _) => open();

        _editor = new InlineNameEditor
        {
            TextStyle = (Style)Application.Current.Resources["SubtitleTextBlockStyle"],
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        AutomationProperties.SetName(_editor, ProjectsText.Get("Home_NewCategoryTitleBox"));
        _editor.Committed += text => Renamed?.Invoke(text);
        _editor.Ended += () =>
        {
            _editor.Visibility = Visibility.Collapsed;
            _open.Visibility = Visibility.Visible;
        };

        Content = new Grid { Children = { _open, _editor } };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Update(category.Name, count);
    }

    public event Action<string>? Renamed;

    public bool IsRenaming => _editor.IsEditing;

    public void Update(string name, int count)
    {
        _name = name;
        _label.Set(name, count);
        if (!_editor.IsEditing) _editor.Text = name;

        string label = ProjectsText.Format("Home_CategoryOpen_Format", name);
        AutomationProperties.SetName(_open, label);
        ToolTipService.SetToolTip(_open, label);
    }

    public void BeginRename()
    {
        _open.Visibility = Visibility.Collapsed;
        _editor.Visibility = Visibility.Visible;
        _editor.Text = _name;
        _editor.BeginEdit();
        StartBringIntoView();
    }
}
