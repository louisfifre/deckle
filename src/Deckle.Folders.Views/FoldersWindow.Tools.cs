using System.Diagnostics;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.FolderMap;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow : IFoldersToolHost
{
    private readonly IReadOnlyList<IFoldersTool> _tools = FoldersToolCatalog.Create();
    private readonly Dictionary<string, IFoldersToolView> _views = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ToggleButton> _toolButtons = new(StringComparer.Ordinal);
    private readonly ShellFileIconProvider _icons = new();
    private CancellationTokenSource? _showing;
    private IFoldersToolView? _centreView;
    private string? _selection;

    IFileIconProvider IFoldersToolHost.Icons => _icons;

    private IFoldersTool DefaultTool => _tools[0];

    private IFoldersTool ActiveTool
    {
        get
        {
            if (Place is not { } place || _folders.Find(place.Root.Path)?.Tool is not { } id) return DefaultTool;
            return _tools.FirstOrDefault(t => t.Id == id) ?? DefaultTool;
        }
    }

    public string ActiveToolIdForReview => ActiveTool.Id;

    private bool _detailsOnWide = true;
    private bool _detailsOnNarrow;

    private bool DetailsChoice => _narrow ? _detailsOnNarrow : _detailsOnWide;

    private bool _showingFolder
    {
        get => _showingFolderValue;
        set
        {
            _showingFolderValue = value;
            BarRow.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private bool _showingFolderValue;

    private TextBlock? _nothingSelected;

    private TextBlock NothingSelected => _nothingSelected ??= new TextBlock
    {
        Text = FoldersText.Get("Details_NothingSelected"),
        Style = (Style)Application.Current.Resources["BodyTextBlockStyle"],
        Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        Padding = new Thickness(24),
    };

    private void BuildToolButtons()
    {
        foreach (IFoldersTool tool in _tools)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            content.Children.Add(new FontIcon { Glyph = tool.Glyph, FontSize = 16 });
            var name = new TextBlock { Text = tool.Name, VerticalAlignment = VerticalAlignment.Center };
            _toolNames.Add(name);
            content.Children.Add(name);
            var button = new ToggleButton
            {
                Content = content,
                Height = 32,
                MinWidth = 36,
                Padding = new Thickness(10, 0, 10, 0),
            };
            ToolTipService.SetToolTip(button, tool.Name);
            AutomationProperties.SetName(button, tool.Name);
            button.Click += (_, _) => OnToolButtonClick(tool);
            _toolButtons[tool.Id] = button;
            ToolButtons.Children.Add(button);
        }
        MarkActiveTool();
    }

    private void OnToolButtonClick(IFoldersTool tool)
    {
        if (ReferenceEquals(tool, ActiveTool)) MarkActiveTool();
        else SwitchTo(tool);
    }

    public bool ClickToolButtonForReview(string toolId)
    {
        ToggleButton button = _toolButtons[toolId];
        if (!button.IsEnabled) return button.IsChecked == true;
        button.IsChecked = button.IsChecked != true;
        OnToolButtonClick(_tools.First(t => t.Id == toolId));
        return button.IsChecked == true;
    }

    public IReadOnlyList<string> PressedToolsForReview => [.. _toolButtons.Where(b => b.Value.IsChecked == true).Select(b => b.Key)];

    private void MarkActiveTool()
    {
        bool inFolder = _history.Current is FolderDestination;
        foreach ((string id, ToggleButton button) in _toolButtons)
            button.IsChecked = ActiveTool.Id == id && inFolder;
    }

    private void SwitchTo(IFoldersTool tool)
    {
        if (Place is not { } place) return;
        StoreTool(place, tool);
        MarkActiveTool();
        _ = ShowCurrentToolAsync();
    }

    private void StoreTool(FolderPlace place, IFoldersTool tool) =>
        _folders.ChangeTool(place.Root.Path, ReferenceEquals(tool, DefaultTool) ? null : tool.Id);

    private async Task ShowCurrentToolAsync()
    {
        if (Place is not { } place) return;
        _showing?.Cancel();
        var showing = new CancellationTokenSource();
        _showing = showing;

        IFoldersTool tool = ActiveTool;
        var clock = Stopwatch.StartNew();
        try
        {
            IFoldersToolView view = ViewOf(tool);
            IFoldersToolView? previousView = _centreView;
            if (previousView is not null && !ReferenceEquals(previousView, view)) previousView.Left();
            if (!ReferenceEquals(previousView, view)) ClearBarForOtherTool();
            _centreView = view;
            CentreHost.Content = view.Content;
            CentreHost.Visibility = Visibility.Visible;
            ReadingShownBefore = CentreReading.IsShown;
            CentreReading.End();
            Select(_selection, null);
            SetRefreshLabel(null);
            await view.ShowAsync(place, _selection, showing.Token);
            if (!showing.IsCancellationRequested)
                DeckleFoldersSource.Log.ToolShown(tool.Id, clock.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.ToolFailed(tool.Id, ExceptionTypeName.Of(ex));
            if (!showing.IsCancellationRequested)
            {
                LastToolFailure = ex;
                ShowToolFailed(tool, place);
            }
        }
    }

    private void ShowToolFailed(IFoldersTool tool, FolderPlace place)
    {
        CentreReading.End();
        _showingFolder = false;
        Select(null, null);

        var message = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(32),
            Spacing = 8,
            MaxWidth = 584,
        };
        message.Children.Add(new TextBlock
        {
            Text = FoldersText.Format("Folders_ToolFailed_Title_Format", tool.Name),
            Style = (Style)Application.Current.Resources["BodyLargeTextBlockStyle"],
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        });
        message.Children.Add(new TextBlock
        {
            Text = FoldersText.Format("Folders_ToolFailed_Body_Format", place.Name),
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        });
        ClearBarForOtherTool();
        CentreHost.Content = new ScrollViewer { Content = message };
        CentreHost.Visibility = Visibility.Visible;
    }

    private IFoldersToolView ViewOf(IFoldersTool tool)
    {
        if (!_views.TryGetValue(tool.Id, out IFoldersToolView? view))
        {
            view = tool.CreateView(this);
            _views[tool.Id] = view;
        }
        return view;
    }

    void IFoldersToolHost.Open(FolderPlace place) => _ = NavigateTo(place);

    private MapInventory? _rememberedMap;

    void IFoldersToolHost.RememberMap(MapInventory map) => _rememberedMap = map.Succeeded ? map : null;

    MapInventory? IFoldersToolHost.RememberedMap(string folder) =>
        _rememberedMap is { } map && FolderPaths.Comparer.Equals(
            System.IO.Path.TrimEndingDirectorySeparator(map.Folder), System.IO.Path.TrimEndingDirectorySeparator(folder)) ? map : null;

    void IFoldersToolHost.Select(string? path, UIElement? details) => Select(path, details);

    private void Select(string? path, UIElement? details)
    {
        _selection = path;
        DetailsHost.Content = details ?? NothingSelected;
        UpdateDetailsPanel();
    }

    private void UpdateDetailsPanel()
    {
        bool shown = DetailsChoice && _showingFolder;
        DetailsToggle.IsEnabled = _showingFolder;
        DetailsToggle.IsChecked = shown;
        DetailsPanel.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnDetailsToggleClick(object sender, RoutedEventArgs e)
    {
        bool on = DetailsToggle.IsChecked == true;
        if (_narrow) _detailsOnNarrow = on;
        else _detailsOnWide = on;
        UpdateDetailsPanel();
    }

    private void OnDetailsAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (DetailsToggle.IsEnabled)
        {
            DetailsToggle.IsChecked = DetailsToggle.IsChecked != true;
            OnDetailsToggleClick(DetailsToggle, new RoutedEventArgs());
        }
        args.Handled = true;
    }

    private readonly ToolTip _refreshTip = new();

    void IFoldersToolHost.SetRefreshLabel(string? label, string? detail) => SetRefreshLabel(label, detail);

    private void SetRefreshLabel(string? label, string? detail = null)
    {
        label ??= FoldersText.Get("Nav_Refresh");
        _refreshTip.Content = detail is null ? label : label + Environment.NewLine + detail;
        if (!ReferenceEquals(ToolTipService.GetToolTip(RefreshButton), _refreshTip)) ToolTipService.SetToolTip(RefreshButton, _refreshTip);
        AutomationProperties.SetName(RefreshButton, label);
        AutomationProperties.SetHelpText(RefreshButton, detail ?? "");
    }

    public string RefreshLabelForReview => _refreshTip.Content as string ?? "";
}
