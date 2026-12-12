using Deckle.FolderMap;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// The window's side of the content bar: the one bar of every tool, in the row
// above the centre. See the comment of the tool seam (IFoldersTool.cs).
public sealed partial class FoldersWindow : IFoldersToolHost
{
    // Tells the tool in the centre what the bar's menus decide.
    private void WireContentBar()
    {
        Bar.DisplayChosen += display => _centreView?.DisplayChosen(display);
        Bar.OptionsChanged += () => _centreView?.ViewOptionsChanged(Bar.Options);
        Bar.ApplyRequested += () => _ = ApplyMarksAsync();
        Bar.StopApplyRequested += StopApplyingMarks;
        Bar.SizeChanged += (_, _) => UpdateBarCompact();
    }

    // The slot and the filter's offer belong to the tool that filled them.
    private void ClearBarForOtherTool()
    {
        BarCommands.Content = null;
        Bar.SetFamilies([]);
        Bar.SetLabels(new Dictionary<string, IReadOnlyList<string>>());
        Bar.SetHidden(0);
        Bar.LockView(null);
        ((IFoldersToolHost)this).SetMarksInView(null, 0, null);
    }

    FolderViewOptions IFoldersToolHost.ViewOptions => Bar.Options;

    FileListDisplay IFoldersToolHost.Display => Bar.Display;

    void IFoldersToolHost.SetDisplayShown(FileListDisplay display) => Bar.ShowDisplay(display);

    void IFoldersToolHost.LockView(string? tooltip) => Bar.LockView(tooltip);

    bool IFoldersToolHost.DisplayChosenByPerson => Bar.DisplayChosenByPerson;

    void IFoldersToolHost.SetFilterState(IReadOnlyList<MapFileFamily> familiesPresent, int hidden,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? labelsPresent)
    {
        Bar.SetFamilies(familiesPresent);
        Bar.SetLabels(labelsPresent ?? new Dictionary<string, IReadOnlyList<string>>());
        Bar.SetHidden(hidden);
    }

    void IFoldersToolHost.SetBarCommands(UIElement? commands)
    {
        BarCommands.Content = commands;
        UpdateBarCompact();
    }

    // ── What the self-check reads and sets ───────────────────────────────

    // The bar as the window shows it: how many bars the tree holds, whether
    // it is on screen, where its first button stands in the window and how
    // tall its row is, whether its four buttons are enabled, and whether the
    // active tool has put commands in its slot.
    public ContentBarReview ContentBarForReview()
    {
        int count = CountContentBars(RootGrid);
        bool visible = BarRow.Visibility == Visibility.Visible && Bar.ActualHeight > 0;
        Windows.Foundation.Point at = Bar.TransformToVisual(RootGrid).TransformPoint(new Windows.Foundation.Point(0, 0));
        // The View may be disabled by the tool (Sizes, Map): it is told apart.
        IReadOnlyList<Microsoft.UI.Xaml.Controls.DropDownButton> buttons = Bar.ButtonsForReview;
        bool others = buttons.Skip(1).All(b => b.IsEnabled) && buttons.All(b => b.Visibility == Visibility.Visible);
        Microsoft.UI.Xaml.Controls.DropDownButton view = buttons[0];
        return new ContentBarReview(count, visible, at.X, at.Y, BarRow.ActualHeight, others, BarCommands.Content is not null,
            view.IsEnabled, Bar.ViewLockedTip);
    }

    private static int CountContentBars(DependencyObject parent)
    {
        int count = parent is ContentBar ? 1 : 0;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            count += CountContentBars(VisualTreeHelper.GetChild(parent, i));
        return count;
    }

    // The choices through the handlers the bar's menus call.
    public void ChooseSortAndGroupForReview(FileSortKey sort, bool descending, FileGrouping group)
    {
        Bar.ChooseSort(sort);
        Bar.ChooseDirection(descending);
        Bar.ChooseGroup(group);
    }

    public void ChooseGroupForReview(FileGrouping group) => Bar.ChooseGroup(group);

    // The bar's View as its menu's item calls it, which the tool in the centre
    // is told of; then the bar as it stood before anything was chosen.
    public void ChooseDisplayForReview(FileListDisplay display) => Bar.ChooseDisplay(display);

    public void ResetDisplayChoiceForReview() => Bar.ResetDisplayChoice();

    // A mark of the bar's Filter, ticked or unticked as a click does.
    public void ChooseMarkForReview(FileMark mark, bool shown) => Bar.ChooseMark(mark, shown);

    // A property of the large rows' line, ticked or unticked in the bar's View
    // menu as a click does; the toggles of that submenu with their state, and
    // whether the submenu is shown (only while Large rows is the view).
    public void ChooseLargeRowsPropertyForReview(string id, bool shown) => Bar.ChooseLargeRowsProperty(id, shown);

    public IReadOnlyList<(string Text, bool IsChecked)> LargeRowsPropertiesForReview => Bar.LargeRowsPropertiesForReview;

    public bool LargeRowsPropertiesMenuShownForReview => Bar.PropertiesMenuShownForReview;

    // The gallery's Hide extensions, as the bar's View menu toggle sets it, and
    // whether the toggle is offered (only while Gallery is the view) and ticked.
    public void ChooseHideExtensionsForReview(bool hide) => Bar.ChooseHideExtensions(hide);

    public bool HideExtensionsMenuShownForReview => Bar.HideExtensionsShownForReview;

    public bool HideExtensionsTickedForReview => Bar.HideExtensionsTickedForReview;

    // A label of the bar's Filter, ticked or unticked as a click does; the
    // grouping by a property (null: none) as the Group menu's click does.
    public void ChooseLabelForReview(string propertyId, string label, bool shown) => Bar.ChooseLabel(propertyId, label, shown);

    public void ChooseGroupPropertyForReview(string propertyId) => Bar.ChooseGroupProperty(propertyId);

    // The Filter's property submenus as the bar builds them: the property's
    // name, then its labels with their state; and the Group menu's property items.
    public IReadOnlyList<(string Property, IReadOnlyList<(string Label, bool IsChecked)> Labels)> FilterLabelsForReview =>
        Bar.FilterLabelsForReview;

    public IReadOnlyList<string> GroupPropertiesForReview => Bar.GroupPropertiesForReview;

    // The bar's View, Sort and Group menus as built: their radio items, the
    // items that are not, and the radio groups.
    public IReadOnlyList<(string Menu, int Radios, int Others, int Groups)> ChoiceMenusForReview => Bar.ChoiceMenusForReview;

    public void ChooseFamilyForReview(MapFileFamily family, bool shown) => Bar.ChooseFamily(family, shown);

    // The families the bar's Filter offers now.
    public IReadOnlyList<MapFileFamily> FilterFamiliesForReview => Bar.FamiliesForReview;
}

public sealed record ContentBarReview(
    int Count, bool Visible, double X, double Y, double RowHeight, bool ButtonsEnabled, bool SlotHasCommands,
    bool ViewEnabled = true, string? ViewTip = null);
