using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.FolderMap;

namespace Deckle.Folders.Views;

// The bar at the top of the content, the one of every tool, held by the window
// (IFoldersTool.cs says how a tool uses it): View (List, Large rows,
// Gallery), Sort, Filter, Group, each a drop-down button that shows its
// current choice. The bar holds the choices for the window's life, so they
// stay from one folder and one tool to the next; the window reads Options and
// is told by OptionsChanged and DisplayChosen. Every menu item calls one of the Choose
// methods, which the self-check calls as well.
internal sealed partial class ContentBar : UserControl
{
    private readonly Dictionary<FileListDisplay, RadioMenuFlyoutItem> _displays = [];
    private readonly Dictionary<FileSortKey, RadioMenuFlyoutItem> _sorts = [];
    private readonly Dictionary<bool, RadioMenuFlyoutItem> _directions = [];
    private readonly Dictionary<FileGrouping, RadioMenuFlyoutItem> _groupings = [];
    private readonly MenuFlyout _filterMenu = new();
    private readonly MenuFlyoutSeparator _propertiesSeparator = new();
    private readonly MenuFlyoutSubItem _propertiesMenu = new() { Text = FoldersText.Get("ContentBar_View_Properties") };
    private readonly ToggleMenuFlyoutItem _hideExtensionsItem = new()
    {
        Text = FoldersText.Get("ContentBar_View_HideExtensions"),
        IsChecked = FoldersToolCatalog.ViewProperties.HideExtensions,
    };
    private IReadOnlyList<MapFileFamily> _families = [];
    private int _hidden;

    public ContentBar()
    {
        InitializeComponent();
        _hideExtensionsItem.Click += (_, _) => ChooseHideExtensions(_hideExtensionsItem.IsChecked);
        ViewButton.Flyout = BuildViewMenu();
        SortButton.Flyout = BuildSortMenu();
        GroupButton.Flyout = BuildGroupMenu();
        FilterButton.Flyout = _filterMenu;
        BuildFilterMenu();
        ApplyButton.Content = FoldersText.Get("Apply_Button");
        StopApplyingButton.Content = FoldersText.Get("Apply_Stop");
        Refresh();
    }

    public FolderViewOptions Options { get; private set; } = new();

    public FileListDisplay Display { get; private set; } = FileListDisplay.List;

    public event Action<FileListDisplay>? DisplayChosen;

    public event Action? OptionsChanged;

    // "Apply marks…" and the Stop beside the progress, which the window answers.
    public event Action? ApplyRequested;

    public event Action? StopApplyRequested;

    // ── What the menus call ───────────────────────────────────────────────

    internal void ChooseDisplay(FileListDisplay display)
    {
        ShowDisplay(display);
        DisplayChosen?.Invoke(display);
    }

    // The display shown, without telling the tool: it is the tool that moved.
    internal void ShowDisplay(FileListDisplay display)
    {
        Display = display;
        _displays[display].IsChecked = true;
        Refresh();
    }

    internal void ChooseSort(FileSortKey sort) => Change(Options with { Sort = sort });

    internal void ChooseDirection(bool descending) => Change(Options with { Descending = descending });

    internal void ChooseGroup(FileGrouping group) => Change(Options with { Group = group });

    // A property of the large rows' line, ticked or unticked as a click does;
    // the choice is kept by ViewProperties and the view that shows it follows.
    internal void ChooseLargeRowsProperty(string id, bool shown)
    {
        ViewProperties choice = FoldersToolCatalog.ViewProperties;
        if (shown) choice.Add(PropertyView.LargeRows, id);
        else choice.Remove(PropertyView.LargeRows, id);
    }

    // The gallery's "Hide extensions", ticked or unticked as a click does; the
    // choice is kept by ViewProperties and the gallery follows.
    internal void ChooseHideExtensions(bool hide)
    {
        _hideExtensionsItem.IsChecked = hide;
        FoldersToolCatalog.ViewProperties.HideExtensions = hide;
    }

    internal bool HideExtensionsShownForReview => _hideExtensionsItem.Visibility == Visibility.Visible;

    internal bool HideExtensionsTickedForReview => _hideExtensionsItem.IsChecked;

    internal void ChooseFamily(MapFileFamily family, bool shown) => Change(Options with
    {
        HiddenFamilies = shown ? Options.HiddenFamilies.Remove(family) : Options.HiddenFamilies.Add(family),
    });

    internal void ChooseMark(FileMark mark, bool shown) => Change(Options with
    {
        HiddenMarks = shown ? Options.HiddenMarks.Remove(mark) : Options.HiddenMarks.Add(mark),
    });

    // ── What the tool tells the bar ───────────────────────────────────────

    // The families the folder holds: the filter offers these only.
    internal void SetFamilies(IReadOnlyList<MapFileFamily> families)
    {
        if (!families.SequenceEqual(_families))
        {
            _families = families;
            BuildFilterMenu();
        }
    }

    // How many files the filters hide, which the Filter button says.
    internal void SetHidden(int hidden)
    {
        _hidden = hidden;
        Refresh();
    }

    // "Apply marks…" is offered while the files of the view hold a Delete mark.
    internal void SetApplyAvailable(bool available) =>
        ApplyButton.Visibility = available && Applying.Visibility == Visibility.Collapsed ? Visibility.Visible : Visibility.Collapsed;

    internal void ShowApplying(int total)
    {
        ApplyButton.Visibility = Visibility.Collapsed;
        ApplyingBar.Maximum = total;
        ApplyingBar.Value = 0;
        ApplyingText.Text = FoldersText.Format("Apply_Progress_Format", 0, total);
        StopApplyingButton.IsEnabled = true;
        Applying.Visibility = Visibility.Visible;
    }

    internal void ReportApplying(int done, int total)
    {
        ApplyingBar.Value = done;
        ApplyingText.Text = FoldersText.Format("Apply_Progress_Format", done, total);
    }

    // The tool says whether to offer the button again once it has read the folder.
    internal void HideApplying() => Applying.Visibility = Visibility.Collapsed;

    private void OnApplyClick(object sender, RoutedEventArgs e) => ApplyRequested?.Invoke();

    private void OnStopApplyingClick(object sender, RoutedEventArgs e)
    {
        StopApplyingButton.IsEnabled = false;
        StopApplyRequested?.Invoke();
    }

    internal bool ApplyShownForReview => ApplyButton.Visibility == Visibility.Visible;

    internal bool ApplyingShownForReview => Applying.Visibility == Visibility.Visible;

    internal string ApplyTextForReview => ApplyButton.Content as string ?? "";

    // For the self-check: the four buttons, and the families the filter offers.
    internal IReadOnlyList<DropDownButton> ButtonsForReview => [ViewButton, SortButton, FilterButton, GroupButton];

    internal IReadOnlyList<MapFileFamily> FamiliesForReview => _families;

    // ── Building ──────────────────────────────────────────────────────────

    private void Change(FolderViewOptions options)
    {
        Options = options;
        _sorts[options.Sort].IsChecked = true;
        _directions[options.Descending].IsChecked = true;
        _groupings[options.Group].IsChecked = true;
        Refresh();
        OptionsChanged?.Invoke();
    }

    private MenuFlyout BuildViewMenu()
    {
        var menu = new MenuFlyout();
        foreach ((FileListDisplay display, string key) in new[]
        {
            (FileListDisplay.List, "Display_List"),
            (FileListDisplay.LargeRows, "Display_LargeRows"),
            (FileListDisplay.Gallery, "Display_Gallery"),
        })
        {
            FileListDisplay chosen = display;
            RadioMenuFlyoutItem item = Radio(key, "View", () => ChooseDisplay(chosen));
            item.IsChecked = display == Display;
            _displays[display] = item;
            menu.Items.Add(item);
        }
        // The properties of the large rows' line, offered while that is the
        // view; built each time the menu opens, so a property made since is there.
        menu.Items.Add(_propertiesSeparator);
        menu.Items.Add(_propertiesMenu);
        // The gallery's one option, offered while that is the view.
        menu.Items.Add(_hideExtensionsItem);
        menu.Opening += (_, _) =>
        {
            BuildPropertiesMenu();
            _hideExtensionsItem.IsChecked = FoldersToolCatalog.ViewProperties.HideExtensions;
        };
        return menu;
    }

    private void BuildPropertiesMenu()
    {
        ViewProperties choice = FoldersToolCatalog.ViewProperties;
        _propertiesMenu.Items.Clear();
        foreach (string id in ViewProperties.Offered(FoldersToolCatalog.ItemProperties))
        {
            string chosen = id;
            _propertiesMenu.Items.Add(Toggle(ListColumn.NameOf(id), choice.Shows(PropertyView.LargeRows, id),
                shown => ChooseLargeRowsProperty(chosen, shown)));
        }
    }

    // For the self-check: the toggles the Properties submenu holds, with their state.
    internal IReadOnlyList<(string Text, bool IsChecked)> LargeRowsPropertiesForReview
    {
        get
        {
            BuildPropertiesMenu();
            return [.. _propertiesMenu.Items.OfType<ToggleMenuFlyoutItem>().Select(i => (i.Text, i.IsChecked))];
        }
    }

    internal bool PropertiesMenuShownForReview => _propertiesMenu.Visibility == Visibility.Visible;

    private MenuFlyout BuildSortMenu()
    {
        var menu = new MenuFlyout();
        foreach ((FileSortKey sort, string key) in new[]
        {
            (FileSortKey.Name, "ContentBar_Sort_Name"),
            (FileSortKey.Type, "ContentBar_Sort_Type"),
            (FileSortKey.Modified, "ContentBar_Sort_Modified"),
            (FileSortKey.Size, "ContentBar_Sort_Size"),
        })
        {
            FileSortKey chosen = sort;
            RadioMenuFlyoutItem item = Radio(key, "SortKey", () => ChooseSort(chosen));
            item.IsChecked = sort == Options.Sort;
            _sorts[sort] = item;
            menu.Items.Add(item);
        }
        menu.Items.Add(new MenuFlyoutSeparator());
        foreach ((bool descending, string key) in new[]
        {
            (false, "ContentBar_Sort_Ascending"),
            (true, "ContentBar_Sort_Descending"),
        })
        {
            bool chosen = descending;
            RadioMenuFlyoutItem item = Radio(key, "SortDirection", () => ChooseDirection(chosen));
            item.IsChecked = descending == Options.Descending;
            _directions[descending] = item;
            menu.Items.Add(item);
        }
        return menu;
    }

    private MenuFlyout BuildGroupMenu()
    {
        var menu = new MenuFlyout();
        foreach ((FileGrouping group, string key) in new[]
        {
            (FileGrouping.None, "ContentBar_Group_None"),
            (FileGrouping.Type, "ContentBar_Group_Type"),
            (FileGrouping.Mark, "ContentBar_Group_Mark"),
        })
        {
            FileGrouping chosen = group;
            RadioMenuFlyoutItem item = Radio(key, "Group", () => ChooseGroup(chosen));
            item.IsChecked = group == Options.Group;
            _groupings[group] = item;
            menu.Items.Add(item);
        }
        return menu;
    }

    // Two submenus of toggles: the families the folder holds, and the marks.
    private void BuildFilterMenu()
    {
        _filterMenu.Items.Clear();
        var types = new MenuFlyoutSubItem { Text = FoldersText.Get("ContentBar_Filter_FileType") };
        foreach (MapFileFamily family in _families)
        {
            MapFileFamily chosen = family;
            types.Items.Add(Toggle(FamilyName(family), !Options.HiddenFamilies.Contains(family), shown => ChooseFamily(chosen, shown)));
        }
        types.IsEnabled = _families.Count > 0;
        _filterMenu.Items.Add(types);

        var marks = new MenuFlyoutSubItem { Text = FoldersText.Get("ContentBar_Filter_Mark") };
        foreach ((FileMark mark, string text) in new[]
        {
            (FileMark.Keep, FoldersText.Get("Marks_Keep")),
            (FileMark.Delete, FoldersText.Get("Marks_Delete")),
            (FileMark.None, FoldersText.Get("ContentBar_Mark_None")),
        })
        {
            FileMark chosen = mark;
            marks.Items.Add(Toggle(text, !Options.HiddenMarks.Contains(mark), shown => ChooseMark(chosen, shown)));
        }
        _filterMenu.Items.Add(marks);
    }

    internal static string FamilyName(MapFileFamily family) => FoldersText.Get("ContentBar_Family_" + family);

    private static RadioMenuFlyoutItem Radio(string key, string group, Action chosen)
    {
        var item = new RadioMenuFlyoutItem { Text = FoldersText.Get(key), GroupName = group };
        item.Click += (_, _) => chosen();
        return item;
    }

    private static ToggleMenuFlyoutItem Toggle(string text, bool isChecked, Action<bool> changed)
    {
        var item = new ToggleMenuFlyoutItem { Text = text, IsChecked = isChecked };
        item.Click += (_, _) => changed(item.IsChecked);
        return item;
    }

    private void Refresh()
    {
        Visibility properties = Display == FileListDisplay.LargeRows ? Visibility.Visible : Visibility.Collapsed;
        Visibility hideExtensions = Display == FileListDisplay.Gallery ? Visibility.Visible : Visibility.Collapsed;
        _propertiesSeparator.Visibility = Display == FileListDisplay.List ? Visibility.Collapsed : Visibility.Visible;
        _hideExtensionsItem.Visibility = hideExtensions;
        _propertiesMenu.Visibility = properties;
        ViewButton.Content = Label("ContentBar_View", FoldersText.Get(Display switch
        {
            FileListDisplay.LargeRows => "Display_LargeRows",
            FileListDisplay.Gallery => "Display_Gallery",
            _ => "Display_List",
        }));
        SortButton.Content = FoldersText.Format("ContentBar_Sort_Label_Format",
            FoldersText.Get("ContentBar_Sort"),
            FoldersText.Get("ContentBar_Sort_" + Options.Sort),
            FoldersText.Get(Options.Descending ? "ContentBar_Sort_Descending" : "ContentBar_Sort_Ascending"));
        GroupButton.Content = Label("ContentBar_Group", FoldersText.Get("ContentBar_Group_" + Options.Group));
        FilterButton.Content = _hidden > 0
            ? FoldersText.Format("ContentBar_Filter_Hidden_Format", FoldersText.Get("ContentBar_Filter"), _hidden)
            : FoldersText.Get("ContentBar_Filter");
    }

    private static string Label(string nameKey, string choice) =>
        FoldersText.Format("ContentBar_Label_Format", FoldersText.Get(nameKey), choice);
}
