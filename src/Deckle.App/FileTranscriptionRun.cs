using Deckle.Diagnostics;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Deckle.App;

public sealed class FileTranscriptionItem(string path) : INotifyPropertyChanged
{
    private const int PreviewLength = 400;

    public string Path { get; } = path;

    public string Name { get; } = System.IO.Path.GetFileName(path);

    public string DurationText { get => _durationText; set => Set(ref _durationText, value); }
    private string _durationText = "";

    public string Text
    {
        get => _text;
        set
        {
            if (!Set(ref _text, value)) return;
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(HasText));
        }
    }
    private string _text = "";

    public string Preview => _text.Length <= PreviewLength ? _text : _text[..PreviewLength];

    public bool HasText => _text.Length > 0;

    public FileTranscriptionState State
    {
        get => _state;
        set
        {
            if (!Set(ref _state, value)) return;
            OnPropertyChanged(nameof(IsWorking));
            OnPropertyChanged(nameof(IsDone));
        }
    }
    private FileTranscriptionState _state;

    public string? OutputPath { get => _outputPath; set => Set(ref _outputPath, value); }
    private string? _outputPath;

    public bool RewriteFailed { get => _rewriteFailed; set => Set(ref _rewriteFailed, value); }
    private bool _rewriteFailed;

    public bool Rewritten { get => _rewritten; set => Set(ref _rewritten, value); }
    private bool _rewritten;

    public bool IsWorking => State is FileTranscriptionState.Transcribing or FileTranscriptionState.Rewriting;

    public bool IsDone => State == FileTranscriptionState.Done;

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public enum FileTranscriptionState
{
    Waiting,
    Transcribing,
    Rewriting,
    Done,
    TranscriptionFailed,
    WriteFailed,
    Stopped,
}

internal sealed class FileTranscriptionRun(
    Func<string, Task<string?>> transcribe,
    Func<string, string>? rewrite,
    Func<string, string, string> write,
    Action<string, string> overwrite)
{
    public async Task RunAsync(IReadOnlyList<FileTranscriptionItem> items, CancellationToken stop = default)
    {
        for (int i = 0; i < items.Count; i++)
        {
            FileTranscriptionItem item = items[i];
            if (item.State != FileTranscriptionState.Waiting) continue;
            if (stop.IsCancellationRequested)
            {
                item.State = FileTranscriptionState.Stopped;
                continue;
            }
            try
            {
                await RunOneAsync(item);
            }
            catch (Exception ex)
            {
                DeckleWindowingSource.Log.WindowOperationFailed(
                    "transcribe-rewrite", "file", "exception", ExceptionTypeName.Of(ex), ex.Message);
                item.State = item.State == FileTranscriptionState.Transcribing
                    ? FileTranscriptionState.TranscriptionFailed
                    : FileTranscriptionState.WriteFailed;
            }
        }
    }

    private async Task RunOneAsync(FileTranscriptionItem item)
    {
        item.State = FileTranscriptionState.Transcribing;
        string? text = await transcribe(item.Path);
        if (string.IsNullOrWhiteSpace(text))
        {
            item.State = FileTranscriptionState.TranscriptionFailed;
            return;
        }

        string path;
        try
        {
            path = write(text, item.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleWindowingSource.Log.WindowOperationFailed(
                "transcribe-rewrite", "write", "exception", ExceptionTypeName.Of(ex), ex.Message);
            item.State = FileTranscriptionState.WriteFailed;
            return;
        }
        item.OutputPath = path;
        item.Text = text;

        if (rewrite is { } rewriteText)
            await RewriteOneAsync(item, rewriteText, overwrite);

        item.State = FileTranscriptionState.Done;
    }

    public static async Task RewriteAllAsync(
        IReadOnlyList<FileTranscriptionItem> items,
        Func<string, string> rewrite,
        Action<string, string> overwrite,
        CancellationToken stop = default)
    {
        foreach (FileTranscriptionItem item in items)
        {
            if (stop.IsCancellationRequested) return;
            if (item.State != FileTranscriptionState.Done || !item.HasText || item.OutputPath is null) continue;
            try
            {
                await RewriteOneAsync(item, rewrite, overwrite);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                DeckleWindowingSource.Log.WindowOperationFailed(
                    "transcribe-rewrite", "write", "exception", ExceptionTypeName.Of(ex), ex.Message);
                item.RewriteFailed = true;
            }
            item.State = FileTranscriptionState.Done;
        }
    }

    private static async Task RewriteOneAsync(
        FileTranscriptionItem item, Func<string, string> rewrite, Action<string, string> overwrite)
    {
        item.State = FileTranscriptionState.Rewriting;
        item.RewriteFailed = false;
        string text = item.Text;
        string rewritten;
        try
        {
            rewritten = await Task.Run(() => rewrite(text));
        }
        catch (Exception ex)
        {
            DeckleWindowingSource.Log.WindowOperationFailed(
                "transcribe-rewrite", "rewrite", "exception", ExceptionTypeName.Of(ex), ex.Message);
            rewritten = "";
        }

        if (string.IsNullOrWhiteSpace(rewritten))
        {
            item.RewriteFailed = true;
            return;
        }
        overwrite(item.OutputPath!, rewritten);
        item.Text = rewritten;
        item.Rewritten = true;
    }
}
