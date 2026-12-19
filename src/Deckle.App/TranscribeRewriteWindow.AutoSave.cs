using Deckle.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.App;

public sealed partial class TranscribeRewriteWindow
{
    private static readonly TimeSpan AutoSaveDelay = TimeSpan.FromMilliseconds(800);

    private FileTranscriptionItem? _openFile;
    private DispatcherQueueTimer? _autoSaveTimer;

    private OpenFileAutoSave? _autoSave;

    private void ScheduleAutoSave()
    {
        if (_openFile is null) return;
        if (_autoSaveTimer is null)
        {
            _autoSaveTimer = DispatcherQueue.CreateTimer();
            _autoSaveTimer.IsRepeating = false;
            _autoSaveTimer.Interval = AutoSaveDelay;
            _autoSaveTimer.Tick += (_, _) => SaveOpenFile();
        }
        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void SaveOpenFile()
    {
        _autoSaveTimer?.Stop();
        if (_autoSave is null) return;
        OpenFileAutoSave.Result result = _autoSave.Save(ReadText());
        if (result.Outcome != OpenFileAutoSave.Outcome.Failed) return;
        Exception ex = result.Error!;
        DeckleWindowingSource.Log.WindowOperationFailed(
            "transcribe-rewrite", "autosave", "exception", ExceptionTypeName.Of(ex), ex.Message);
        ShowNotice(InfoBarSeverity.Error,
            "TranscribeRewrite_AutoSaveFailed_Title", "TranscribeRewrite_AutoSaveFailed_Body");
    }

    private void CloseOpenFile()
    {
        SaveOpenFile();
        _openFile = null;
        _autoSave = null;
    }
}
