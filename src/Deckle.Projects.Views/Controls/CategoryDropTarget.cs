using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Windows.ApplicationModel.DataTransfer;

namespace Deckle.Projects.Views;

internal static class CategoryDropTarget
{
    private const string Namespace = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    public static FrameworkElement Attach(
        UIElement content, Func<string> categoryName, Func<string, bool> alreadyThere, Action<string> onDrop)
    {
        var frame = (Border)XamlReader.Load(
            $"<Border xmlns=\"{Namespace}\" Margin=\"-8\" BorderThickness=\"2\" Visibility=\"Collapsed\" IsHitTestVisible=\"False\" "
            + "Background=\"{ThemeResource SubtleFillColorSecondaryBrush}\" BorderBrush=\"{ThemeResource AccentFillColorDefaultBrush}\" "
            + "CornerRadius=\"{ThemeResource OverlayCornerRadius}\" />");

        var target = new Grid
        {
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            AllowDrop = true,
            Children = { frame, content },
        };

        void Show(bool shown) => frame.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;

        target.DragEnter += (_, e) => Show(ProjectDragData.IsProject(e.DataView) && !IsNoOp(e.DataView));

        target.DragOver += (_, e) =>
        {
            if (!ProjectDragData.IsProject(e.DataView)) return;
            if (IsNoOp(e.DataView))
            {
                e.AcceptedOperation = DataPackageOperation.None;
                Show(false);
                return;
            }
            e.AcceptedOperation = DataPackageOperation.Move;
            e.DragUIOverride.Caption = ProjectsText.Format("Home_DropCaption_Format", categoryName());
            e.DragUIOverride.IsGlyphVisible = false;
            e.DragUIOverride.IsContentVisible = true;
            Show(true);
        };

        target.DragLeave += (_, e) =>
        {
            Windows.Foundation.Point at = e.GetPosition(target);
            bool outside = at.X < 0 || at.Y < 0 || at.X >= target.ActualWidth || at.Y >= target.ActualHeight;
            if (ReferenceEquals(e.OriginalSource, target) || outside) Show(false);
        };

        target.Drop += async (_, e) =>
        {
            Show(false);
            DragOperationDeferral deferral = e.GetDeferral();
            try
            {
                string? projectId = await ProjectDragData.TakeAsync(e.DataView);
                if (projectId is not null) onDrop(projectId);
            }
            finally
            {
                deferral.Complete();
            }
        };

        bool IsNoOp(DataPackageView data) => ProjectDragData.PeekId(data) is { } id && alreadyThere(id);

        return target;
    }
}
