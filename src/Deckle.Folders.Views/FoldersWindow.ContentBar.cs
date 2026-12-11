using Deckle.FolderMap;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow : IFoldersToolHost
{
    private void WireContentBar()
    {
        Bar.DisplayChosen += display => _centreView?.DisplayChosen(display);
        Bar.OptionsChanged += () => _centreView?.ViewOptionsChanged(Bar.Options);
        Bar.ApplyRequested += () => _ = ApplyMarksAsync();
        Bar.StopApplyRequested += StopApplyingMarks;
        Bar.SizeChanged += (_, _) => UpdateBarCompact();
    }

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

    public ContentBarReview ContentBarForReview()
    {
        int count = CountContentBars(RootGrid);
        bool visible = BarRow.Visibility == Visibility.Visible && Bar.ActualHeight > 0;
        Windows.Foundation.Point at = Bar.TransformToVisual(RootGrid).TransformPoint(new Windows.Foundation.Point(0, 0));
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

    public void ChooseSortAndGroupForReview(FileSortKey sort, bool descending, FileGrouping group)
    {
        Bar.ChooseSort(sort);
        Bar.ChooseDirection(descending);
        Bar.ChooseGroup(group);
    }

    public void ChooseGroupForReview(FileGrouping group) => Bar.ChooseGroup(group);

    public void ChooseDisplayForReview(FileListDisplay display) => Bar.ChooseDisplay(display);

    public void ResetDisplayChoiceForReview() => Bar.ResetDisplayChoice();

    public void ChooseMarkForReview(FileMark mark, bool shown) => Bar.ChooseMark(mark, shown);

    public void ChooseLargeRowsPropertyForReview(string id, bool shown) => Bar.ChooseLargeRowsProperty(id, shown);

    public IReadOnlyList<(string Text, bool IsChecked)> LargeRowsPropertiesForReview => Bar.LargeRowsPropertiesForReview;

    public bool LargeRowsPropertiesMenuShownForReview => Bar.PropertiesMenuShownForReview;

    public void ChooseHideExtensionsForReview(bool hide) => Bar.ChooseHideExtensions(hide);

    public bool HideExtensionsMenuShownForReview => Bar.HideExtensionsShownForReview;

    public bool HideExtensionsTickedForReview => Bar.HideExtensionsTickedForReview;

    public void ChooseLabelForReview(string propertyId, string label, bool shown) => Bar.ChooseLabel(propertyId, label, shown);

    public void ChooseGroupPropertyForReview(string propertyId) => Bar.ChooseGroupProperty(propertyId);

    public IReadOnlyList<(string Property, IReadOnlyList<(string Label, bool IsChecked)> Labels)> FilterLabelsForReview =>
        Bar.FilterLabelsForReview;

    public IReadOnlyList<string> GroupPropertiesForReview => Bar.GroupPropertiesForReview;

    public IReadOnlyList<(string Menu, int Radios, int Others, int Groups)> ChoiceMenusForReview => Bar.ChoiceMenusForReview;

    public void ChooseFamilyForReview(MapFileFamily family, bool shown) => Bar.ChooseFamily(family, shown);

    public IReadOnlyList<MapFileFamily> FilterFamiliesForReview => Bar.FamiliesForReview;
}

public sealed record ContentBarReview(
    int Count, bool Visible, double X, double Y, double RowHeight, bool ButtonsEnabled, bool SlotHasCommands,
    bool ViewEnabled = true, string? ViewTip = null);
