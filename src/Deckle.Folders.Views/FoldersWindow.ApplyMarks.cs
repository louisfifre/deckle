using Deckle.Core;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    private string? _marksFolder;
    private int _marksDeletes;
    private Func<IReadOnlyList<PhotoFile>>? _marksFiles;
    private bool _applyingMarks;
    private CancellationTokenSource? _applyCancel;
    private ContentDialog? _summary;
    private MarksPlan? _summaryPlan;

    internal event Action? SummaryOpened;

    bool IFoldersToolHost.ApplyingMarks => _applyingMarks;

    void IFoldersToolHost.SetMarksInView(string? folder, int deletes, Func<IReadOnlyList<PhotoFile>>? files)
    {
        _marksFolder = folder;
        _marksDeletes = folder is null || files is null ? 0 : deletes;
        _marksFiles = files;
        Bar.SetApplyAvailable(_marksDeletes > 0);
        if (ApplyNotice.IsOpen && _applyNoticeFolder is { } noticed
            && (folder is null || !FolderPaths.Comparer.Equals(noticed, folder)))
        {
            ApplyNotice.IsOpen = false;
        }
    }

    private string? _applyNoticeFolder;

    internal async Task ApplyMarksAsync()
    {
        try
        {
            await ApplyCoreAsync();
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.MarksApplyFailed(ExceptionTypeName.Of(ex));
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

        var progress = new Progress<int>(done => Bar.ReportApplying(done, total));
        using var cancel = new CancellationTokenSource();
        _applyCancel = cancel;
        MarksOutcome? outcome = null;
        try
        {
            outcome = await FoldersToolCatalog.MarkQueue.Run(() =>
                MarksApplier.Execute(plan, FoldersToolCatalog.MarkStoreOf, new ShellRecycleBin(), progress, cancel.Token,
                    FoldersToolCatalog.DescriptionsOf, FoldersToolCatalog.ItemProperties));
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.MarksApplyFailed(ExceptionTypeName.Of(ex));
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

    public (bool Shown, string Text) ApplyButtonForReview() => (Bar.ApplyShownForReview, Bar.ApplyTextForReview);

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

    public void CloseApplySummaryForReview() => CloseSummary();
}

public sealed record ApplySummaryReview(
    int Files, long Bytes, int Kept, int Unmarked, string Title, string ConfirmText, string CancelText);
