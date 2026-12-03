using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// What "Rename by date taken…" shows before anything moves (spec, "Sorting
// photos" 10, and the outcome "nothing changes on the disk until seen and
// confirmed"): for each selected photo its current name and the name it will
// take, the date first as PhotoRenamer builds it, then the photos left out
// with the reason. Its main button, "Rename", is the only way to the disk;
// "Cancel", Esc and a click outside leave everything as it was.
//
// A ContentDialog, as the summary of the marks is: the system's own surface
// for a decision that blocks the window. With nothing to rename the main
// button is off and the dialog says why.
//
// Shared by the file tool and the photo tool, whose menus both offer it.
internal sealed class RenameByDateDialog
{
    private const int FailuresShown = 5;

    private readonly List<(string Current, string New)> _lines = [];
    private readonly List<(string Name, string Reason)> _leftOut = [];

    public RenameByDateDialog(RenamePlan plan, XamlRoot root)
    {
        Plan = plan;
        var body = new StackPanel { Spacing = 12, MinWidth = 420 };

        if (plan.Renames.Count == 0)
        {
            body.Children.Add(new TextBlock { Text = FoldersText.Get("Photos_Rename_Nothing"), TextWrapping = TextWrapping.Wrap });
        }
        else
        {
            var list = new StackPanel { Spacing = 8 };
            foreach (PlannedRename rename in plan.Renames)
            {
                _lines.Add((rename.Photo.Name, rename.NewName));
                list.Children.Add(Row(rename.Photo.Name, rename.NewName));
            }
            body.Children.Add(list);
        }

        if (plan.Skipped.Count > 0)
        {
            var left = new StackPanel { Spacing = 4 };
            left.Children.Add(new TextBlock
            {
                Text = PhotoText.Count("Photos_Rename_LeftOut", plan.Skipped.Count),
                Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            });
            foreach (SkippedRename skipped in plan.Skipped)
            {
                string reason = FoldersText.Get(ReasonKey(skipped.Reason));
                _leftOut.Add((skipped.Photo.Name, reason));
                left.Children.Add(Secondary(FoldersText.Format("Photos_Rename_LeftOutRow_Format", skipped.Photo.Name, reason)));
            }
            body.Children.Add(left);
        }

        Dialog = new ContentDialog
        {
            XamlRoot = root,
            Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"],
            Title = FoldersText.Get("Photos_Rename_Title"),
            // Long lists scroll inside the dialog rather than grow past the window.
            Content = new ScrollViewer { Content = body, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            PrimaryButtonText = FoldersText.Get("Photos_Rename_Confirm"),
            IsPrimaryButtonEnabled = plan.Renames.Count > 0,
            CloseButtonText = FoldersText.Get("Photos_Rename_Cancel"),
            DefaultButton = plan.Renames.Count > 0 ? ContentDialogButton.Primary : ContentDialogButton.Close,
        };
    }

    // The whole gesture, for both tools: the plan is made off the UI thread,
    // the dialog shows it, and only its main button hands the plan to execute
    // (the view's, which runs it on its store queue). Null when the person
    // cancelled or there was nothing to show: nothing changed. opened is told
    // when the dialog is on screen, for the self-check to read it.
    public static async Task<IReadOnlyList<RenameResult>?> RunAsync(
        XamlRoot? root, string folder, IReadOnlyList<PhotoFile> photos,
        Action<RenameByDateDialog>? opened, Func<RenamePlan, Task<IReadOnlyList<RenameResult>>> execute)
    {
        RenamePlan plan = await Task.Run(() => PhotoRenamer.Plan(folder, photos));
        if (root is null || (plan.Renames.Count == 0 && plan.Skipped.Count == 0)) return null;

        var dialog = new RenameByDateDialog(plan, root);
        dialog.Dialog.Opened += (_, _) => opened?.Invoke(dialog);
        if (await dialog.Dialog.ShowAsync() != ContentDialogResult.Primary) return null;
        return await execute(plan);
    }

    public ContentDialog Dialog { get; }

    public RenamePlan Plan { get; }

    // The current and the new name of each row as the dialog draws them, for
    // the self-check to compare with what the rule gives.
    public IReadOnlyList<(string Current, string New)> Lines => _lines;

    // The photos left out with the reason as the dialog says it.
    public IReadOnlyList<(string Name, string Reason)> LeftOut => _leftOut;

    // The bar's title and message once the renaming has run; null when every
    // photo took its name. One line per photo that did not, with its reason.
    public static (string Title, string Message)? Failures(IReadOnlyList<RenameResult> results)
    {
        RenameResult[] failed = [.. results.Where(r => r.Status != RenameStatus.Renamed)];
        if (failed.Length == 0) return null;
        IEnumerable<string> lines = failed.Take(FailuresShown)
            .Select(r => FoldersText.Format("Photos_Rename_Failure_Format", r.Photo.Name, FoldersText.Get(FailureKey(r.Status))));
        string message = string.Join('\n', lines);
        int more = failed.Length - FailuresShown;
        if (more > 0) message += "\n" + FoldersText.Format("Photos_Rename_FailureMore_Format", more);
        return (PhotoText.Count("Photos_Rename_Failed", failed.Length), message);
    }

    private static string ReasonKey(RenameSkipReason reason) => reason switch
    {
        RenameSkipReason.NoDateTaken => "Photos_Rename_Skip_NoDate",
        _ => "Photos_Rename_Skip_AlreadyNamed",
    };

    private static string FailureKey(RenameStatus status) => status switch
    {
        RenameStatus.Missing => "Photos_Rename_Reason_Missing",
        RenameStatus.TargetTaken => "Photos_Rename_Reason_TargetTaken",
        RenameStatus.NotDone => "Photos_Rename_Reason_NotDone",
        _ => "Photos_Rename_Reason_Failed",
    };

    private static StackPanel Row(string current, string renamed)
    {
        var row = new StackPanel();
        row.Children.Add(Secondary(current));
        var name = new TextBlock { Text = renamed, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = false };
        row.Children.Add(name);
        return row;
    }

    private static TextBlock Secondary(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
    };
}
