using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

// "Apply marks…", the one command of every tool that gives marks (spec,
// "Marking files to keep or delete" 4 to 7). The bar offers it, in the same
// place whatever the tool, while the files the tool shows hold a Delete mark;
// it acts on those files, the filters applied, and on nothing else.
//
// Nothing changes on the disk until the person has seen what will happen: a
// ContentDialog says how many files go to the Recycle Bin and what they weigh,
// that they can be recovered, and that the kept and the unmarked do not
// change. Only its main button moves them. Afterwards the folder is shown
// again, so the moved files leave the view, and what could not be moved is
// named in a bar, each file with its reason (ApplyFailure); a file that
// stayed keeps its mark. Stop, beside the progress in the bar, skips the
// files not yet done.
public sealed partial class FoldersWindow
{
    private string? _marksFolder;
    private int _marksDeletes;
    private Func<IReadOnlyList<PhotoFile>>? _marksFiles;
    private bool _applyingMarks;
    private CancellationTokenSource? _applyCancel;
    private ContentDialog? _summary;
    private MarksPlan? _summaryPlan;

    // Raised when the summary is on screen, for the self-check to photograph it.
    internal event Action? SummaryOpened;

    bool IFoldersToolHost.ApplyingMarks => _applyingMarks;

    void IFoldersToolHost.SetMarksInView(string? folder, int deletes, Func<IReadOnlyList<PhotoFile>>? files)
    {
        _marksFolder = folder;
        _marksDeletes = folder is null || files is null ? 0 : deletes;
        _marksFiles = files;
        Bar.SetApplyAvailable(_marksDeletes > 0);
        // The bar of a folder the last apply was about closes in another folder.
        if (ApplyNotice.IsOpen && _applyNoticeFolder is { } noticed
            && (folder is null || !FolderPaths.Comparer.Equals(noticed, folder)))
        {
            ApplyNotice.IsOpen = false;
        }
    }

    private string? _applyNoticeFolder;

    // async void's edge is the bar's event; this is what it and the self-check call.
    internal async Task ApplyMarksAsync()
    {
        try
        {
            await ApplyCoreAsync();
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.MarksApplyFailed(ex.GetType().Name);
            _applyingMarks = false;
            Bar.HideApplying();
            Bar.SetApplyAvailable(_marksDeletes > 0);
            ShowApplyFailed();
        }
    }

    private async Task ApplyCoreAsync()
    {
        if (_marksFolder is not { } folder || _marksFiles is not { } filesOf || _applyingMarks || _summary is not null) return;
        if (Content?.XamlRoot is not { } root) return;

        IReadOnlyList<PhotoFile> files = filesOf();
        // After any mark write the queue still holds, so the plan reads the marks as given.
        MarksPlan plan = await FoldersToolCatalog.MarkQueue.Run(() =>
            MarksApplier.Plan(files, FoldersToolCatalog.MarkStoreOf));
        if (plan.IsEmpty) return;

        _summaryPlan = plan;
        _summary = ApplySummary.Create(plan, root, ((IFoldersToolHost)this).Icons);
        _summary.Opened += (_, _) => SummaryOpened?.Invoke();
        ContentDialogResult answer;
        try
        {
            answer = await _summary.ShowAsync();
        }
        finally
        {
            _summary = null;
            _summaryPlan = null;
        }
        if (answer != ContentDialogResult.Primary) return;
        await ExecuteMarksAsync(folder, plan);
    }

    internal void CloseSummary() => _summary?.Hide();

    private async Task ExecuteMarksAsync(string folder, MarksPlan plan)
    {
        _applyingMarks = true;
        ApplyNotice.IsOpen = false;
        int total = plan.Recycles.Count;
        Bar.ShowApplying(total);

        // Progress<T> made here posts its reports back to the UI thread.
        var progress = new Progress<int>(done => Bar.ReportApplying(done, total));
        // Stop bounds the wait: the files not yet recycled come back "not done"
        // and stay in the folder with their marks. The queue's turn is not given
        // up (a file being recycled finishes), only the rest is skipped.
        using var cancel = new CancellationTokenSource();
        _applyCancel = cancel;
        MarksOutcome? outcome = null;
        try
        {
            // The files may lie in several folders (the Map's): each folder's
            // shared store settles its own marks.
            outcome = await FoldersToolCatalog.MarkQueue.Run(() =>
                MarksApplier.Execute(plan, FoldersToolCatalog.MarkStoreOf, new ShellRecycleBin(), progress, cancel.Token,
                    FoldersToolCatalog.DescriptionsOf, FoldersToolCatalog.ItemProperties));
        }
        catch (Exception ex)
        {
            // Some files may be in the bin already, so the folder is read
            // again below as it is now.
            DeckleFoldersSource.Log.MarksApplyFailed(ex.GetType().Name);
        }
        finally
        {
            _applyCancel = null;
            _applyingMarks = false;
            Bar.HideApplying();
            Bar.SetApplyAvailable(_marksDeletes > 0);
        }

        _applyNoticeFolder = folder;
        if (outcome is not null) ShowApplyOutcome(outcome);
        else ShowApplyFailed();
        // The moved files leave the view: the tool reads the folder again, and
        // tells the bar what is left to apply.
        if (Place is { } place && FolderPaths.Comparer.Equals(place.Path, folder)) await ShowPlaceAsync();
    }

    private void StopApplyingMarks()
    {
        try { _applyCancel?.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private void ShowApplyFailed()
    {
        ApplyNotice.Severity = InfoBarSeverity.Error;
        ApplyNotice.Title = FoldersText.Get("Apply_Failed_Title");
        ApplyNotice.Message = FoldersText.Get("Apply_Failed_Message");
        ApplyNotice.Content = null;
        ApplyNotice.IsOpen = true;
    }

    // A file that stayed in its folder is a warning: nothing was lost and its
    // mark is still on it, so applying again retries it. One destroyed instead
    // of recycled is an error, said plainly; the bin's guard should never let
    // it happen. A run where every file reached the bin says nothing.
    private void ShowApplyOutcome(MarksOutcome outcome)
    {
        IReadOnlyList<string> destroyed = outcome.Destroyed;
        IReadOnlyList<ApplyFailure> failures = outcome.Failures;
        if (destroyed.Count > 0)
        {
            ApplyNotice.Severity = InfoBarSeverity.Error;
            ApplyNotice.Title = PhotoText.Count("Apply_Destroyed_Title", destroyed.Count);
            ApplyNotice.Message = PhotoText.Names(destroyed);
            ApplyNotice.Content = null;
            ApplyNotice.IsOpen = true;
        }
        else if (failures.Count > 0)
        {
            ApplyNotice.Severity = InfoBarSeverity.Warning;
            ApplyNotice.Title = PhotoText.Count("Apply_Stayed_Title", failures.Count);
            ApplyNotice.Message = "";
            ApplyNotice.Content = FailureList(failures);
            ApplyNotice.IsOpen = true;
        }
    }

    // One line per file: its name, then its reason in words. A long list
    // scrolls inside the bar rather than push the folder off the window.
    private static ScrollViewer FailureList(IReadOnlyList<ApplyFailure> failures)
    {
        var lines = new StackPanel { Spacing = 2 };
        foreach (ApplyFailure failure in failures)
        {
            lines.Children.Add(new TextBlock
            {
                Text = FailureLine(failure),
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true,
            });
        }
        return new ScrollViewer { MaxHeight = 140, Content = lines };
    }

    internal static string FailureLine(ApplyFailure failure) =>
        FoldersText.Format("Apply_Failure_Format", failure.Name, FoldersText.Get(failure.ResourceKey));

    // ── What the self-check reads and does ───────────────────────────────

    // Whether "Apply marks…" is offered in the bar now, and its words.
    public (bool Shown, string Text) ApplyButtonForReview() => (Bar.ApplyShownForReview, Bar.ApplyTextForReview);

    // Presses "Apply marks…" as a click does and returns once the summary is
    // on screen, with what it says; null when it did not open in five seconds.
    // The summary stays open: CloseApplySummaryForReview cancels it.
    public async Task<ApplySummaryReview?> OpenApplySummaryForReviewAsync()
    {
        var opened = new TaskCompletionSource<bool>();
        void OnOpened() => opened.TrySetResult(true);
        SummaryOpened += OnOpened;
        try
        {
            Task applying = ApplyMarksAsync();
            Task first = await Task.WhenAny(opened.Task, applying, Task.Delay(TimeSpan.FromSeconds(5)));
            if (first != opened.Task || _summary is null || _summaryPlan is not { } plan) return null;
            return new ApplySummaryReview(plan.Recycles.Count, plan.RecycleBytes, plan.KeptUnchanged, plan.Unmarked,
                _summary.Title as string ?? "", _summary.PrimaryButtonText, _summary.CloseButtonText);
        }
        finally
        {
            SummaryOpened -= OnOpened;
        }
    }

    // Cancel: nothing moves.
    public void CloseApplySummaryForReview() => CloseSummary();
}

public sealed record ApplySummaryReview(
    int Files, long Bytes, int Kept, int Unmarked, string Title, string ConfirmText, string CancelText);
