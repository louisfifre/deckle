using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Deckle.Projects.Views;

internal sealed class ProjectGrid : UserControl
{
    private readonly ProjectsContext _context;
    private readonly IProjectCardCommands _commands;
    private readonly ItemsRepeater _repeater;

    private readonly ObservableCollection<UIElement> _items = [];
    private readonly List<string> _keys = [];
    private readonly Dictionary<string, ProjectCard> _cards = [];

    private IReadOnlyList<ProjectEntry> _projects = [];
    private string _categoryName = "";
    private Action? _openCategory;
    private CardGridPlan? _plan;
    private double _width;
    private bool _showAll;
    private List<string> _shownIds = [];

    public ProjectGrid(ProjectsContext context, IProjectCardCommands commands)
    {
        _context = context;
        _commands = commands;
        _repeater = new ItemsRepeater
        {
            Layout = new UniformGridLayout
            {
                Orientation = Orientation.Horizontal,
                MinItemWidth = CardGridCapacity.MinCardWidth,
                MinItemHeight = (double)Application.Current.Resources["ProjectsCardMinHeight"],
                MinColumnSpacing = CardGridCapacity.Gap,
                MinRowSpacing = CardGridCapacity.Gap,
                ItemsStretch = UniformGridLayoutItemsStretch.Fill,
            },
            ItemsSource = _items,
        };
        Content = _repeater;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        SizeChanged += (_, e) => Replan(e.NewSize.Width, force: false);
    }

    public event Action<IReadOnlyList<ProjectEntry>>? ShownChanged;

    public IReadOnlyList<ProjectEntry> Shown => _plan is null ? [] : [.. _projects.Take(_plan.CardsShown)];

    public bool ShowsMoreTile => _plan?.ShowsMoreTile ?? false;

    public int ColumnsForReview => _plan?.Columns ?? 0;

    public void SetProjects(IReadOnlyList<ProjectEntry> projects, string categoryName, Action? openCategory)
    {
        _projects = projects;
        _categoryName = categoryName;
        _openCategory = openCategory;
        Replan(_width, force: true);
    }

    public void ShowAll()
    {
        _showAll = true;
        Replan(_width, force: true);
    }

    public void Refresh(string projectId)
    {
        if (_cards.TryGetValue(projectId, out ProjectCard? card)) card.Refresh();
    }

    public void RefreshAll()
    {
        foreach (ProjectCard card in _cards.Values) card.Refresh();
    }

    public ProjectCard? CardOf(string projectId) => _cards.GetValueOrDefault(projectId);

    protected override Size MeasureOverride(Size availableSize)
    {
        if (!double.IsInfinity(availableSize.Width)) Replan(availableSize.Width, force: false, inMeasure: true);
        return base.MeasureOverride(availableSize);
    }

    private void Replan(double width, bool force, bool inMeasure = false)
    {
        if (width <= 0 || double.IsNaN(width)) return;
        _width = width;

        CardGridPlan plan = CardGridCapacity.Plan(width, _projects.Count);
        if (_showAll) plan = plan with { CardsShown = _projects.Count, MoreCount = 0 };
        if (plan == _plan && !force) return;
        _plan = plan;

        List<string> keys = [.. _projects.Take(plan.CardsShown).Select(p => p.Id)];
        if (plan.ShowsMoreTile && _openCategory is not null) keys.Add($"more:{plan.MoreCount}:{_categoryName}");

        for (int i = _keys.Count - 1; i >= 0; i--)
            if (!keys.Contains(_keys[i])) RemoveAt(i);
        for (int i = 0; i < keys.Count; i++)
        {
            if (i < _keys.Count && _keys[i] == keys[i]) continue;
            int elsewhere = _keys.IndexOf(keys[i]);
            if (elsewhere > i) RemoveAt(elsewhere);
            Insert(i, keys[i], plan);
        }
        while (_keys.Count > keys.Count) RemoveAt(_keys.Count - 1);

        RefreshAll();

        List<string> shownIds = [.. _projects.Take(plan.CardsShown).Select(p => p.Id)];
        if (!shownIds.SequenceEqual(_shownIds))
        {
            _shownIds = shownIds;
            if (inMeasure) DispatcherQueue.TryEnqueue(() => ShownChanged?.Invoke(Shown));
            else ShownChanged?.Invoke(Shown);
        }
    }

    private void RemoveAt(int index)
    {
        _cards.Remove(_keys[index]);
        _keys.RemoveAt(index);
        _items.RemoveAt(index);
    }

    private void Insert(int index, string key, CardGridPlan plan)
    {
        UIElement element;
        if (_projects.FirstOrDefault(p => p.Id == key) is { } project)
        {
            var card = new ProjectCard(_context, _commands, project);
            _cards[key] = card;
            element = card;
        }
        else
        {
            element = new MoreTile(plan, _categoryName, _openCategory!);
        }
        _keys.Insert(index, key);
        _items.Insert(index, element);
    }
}
