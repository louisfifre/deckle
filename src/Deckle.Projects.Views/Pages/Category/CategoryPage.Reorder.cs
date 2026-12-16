using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation.Collections;

namespace Deckle.Projects.Views;

internal sealed partial class CategoryPage
{
    private bool _dragging;

    private void Wire()
    {
        Rows.Items.VectorChanged += OnItemsChanged;
    }

    private void OnDragItemsStarting(object sender, DragItemsStartingEventArgs e)
    {
        if (e.Items.OfType<CategoryRow>().Any(row => !row.GripPressed))
        {
            e.Cancel = true;
            return;
        }
        _dragging = true;
    }

    private void OnDragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        _dragging = false;
        CommitOrder();
    }

    private void OnItemsChanged(IObservableVector<object> sender, IVectorChangedEventArgs args)
    {
        if (_building || _dragging) return;
        if (args.CollectionChange == CollectionChange.ItemInserted
            && args.Index < Rows.Items.Count
            && Rows.Items[(int)args.Index] is CategoryRow moved)
            AnnounceMove(moved, (int)args.Index);
        CommitOrder();
    }

    private void AnnounceMove(CategoryRow row, int index)
    {
        string name = AutomationProperties.GetName(row);
        string text = ProjectsText.Format("Category_Moved_Format", name, index + 1, Rows.Items.Count);
        FrameworkElementAutomationPeer.FromElement(Rows)?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted,
            AutomationNotificationProcessing.ImportantMostRecent,
            text,
            "ProjectsRowMoved");
    }

    private void CommitOrder()
    {
        List<string> ordered = [.. RowControls().Select(r => r.ProjectId)];
        if (ordered.SequenceEqual(ProjectsHere().Select(p => p.Id))) return;
        _context.Store.ReorderInCategory(_categoryId, ordered);
    }
}
