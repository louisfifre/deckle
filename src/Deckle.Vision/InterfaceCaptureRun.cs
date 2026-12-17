using System.Diagnostics;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Vision;

public sealed class InterfaceCaptureRun
{
    public static string CapturesDirectory
        => Path.Combine(AppPaths.DiagnosticsDirectory, "interface-captures");

    private readonly string _workId = WorkId.Next();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly HashSet<string> _taken = new(StringComparer.OrdinalIgnoreCase);
    private readonly InterfaceCaptureIndex _index;

    private InterfaceCaptureRun(string directory, DateTimeOffset startedAt)
    {
        Directory = directory;
        _index = new InterfaceCaptureIndex(startedAt);
    }

    public string Directory { get; }
    public int Captured => _index.Captures.Count;
    public int Failed => _index.Failures.Count;

    public string? LastFile { get; private set; }

    public static InterfaceCaptureRun Begin(DateTimeOffset startedAt)
        => Begin(startedAt, Path.Combine(CapturesDirectory, InterfaceCaptureNames.FolderName(startedAt)));

    public static InterfaceCaptureRun Begin(DateTimeOffset startedAt, string directory)
    {
        var run = new InterfaceCaptureRun(directory, startedAt);
        DeckleVisionSource.Log.InterfaceCaptureStarted(run._workId, RelativeToDataRoot(directory));
        try
        {
            System.IO.Directory.CreateDirectory(directory);
        }
        catch (Exception ex)
        {
            run.Stop("create_folder", ex, writeIndex: false);
            throw;
        }
        return run;
    }

    public void Stop(string step, Exception ex) => Stop(step, ex, writeIndex: true);

    private void Stop(string step, Exception ex, bool writeIndex)
    {
        DeckleVisionSource.Log.InterfaceCaptureStopped(_workId, step, ExceptionTypeName.Of(ex), ex.Message);
        if (writeIndex) Complete(step);
        else DeckleVisionSource.Log.InterfaceCaptureCompleted(
            _workId, step, Captured, Failed, _clock.ElapsedMilliseconds);
    }

    public async Task<bool> CaptureAsync(nint hwnd, string window, string? page = null, string? pageLabel = null)
    {
        string name = InterfaceCaptureNames.Unique(InterfaceCaptureNames.BaseName(window, page), _taken);
        string file = name + InterfaceCaptureNames.FileExtension;
        string path = Path.Combine(Directory, file);
        var clock = Stopwatch.StartNew();
        LastFile = null;
        try
        {
            (int width, int height) = await WindowSnapshot.CaptureToPngAsync(hwnd, path);
            string title = WindowSnapshotInterop.GetTitle(hwnd);
            _index.Add(new InterfaceCaptureEntry(file, InterfaceCaptureNames.Slug(window), pageLabel, title, width, height));
            DeckleVisionSource.Log.InterfaceWindowCaptured(
                _workId, RelativeToDataRoot(path), width, height, clock.ElapsedMilliseconds);
            LastFile = file;
            return true;
        }
        catch (WindowSnapshotException ex)
        {
            Exception cause = ex.InnerException ?? ex;
            _index.Add(new InterfaceCaptureFailure(name, ex.Step, ExceptionTypeName.Of(cause)));
            DeckleVisionSource.Log.InterfaceWindowCaptureFailed(
                _workId, name, ex.Step, ExceptionTypeName.Of(cause), cause.Message);
            return false;
        }
    }

    public void Complete(string? outcome = null)
    {
        try
        {
            File.WriteAllText(Path.Combine(Directory, InterfaceCaptureNames.IndexFileName), _index.ToJson());
        }
        catch (Exception ex)
        {
            DeckleVisionSource.Log.InterfaceWindowCaptureFailed(
                _workId, InterfaceCaptureNames.IndexFileName, "write_index", ExceptionTypeName.Of(ex), ex.Message);
            outcome ??= "write_index";
        }

        outcome ??= Failed == 0 ? "completed" : Captured == 0 ? "failed" : "partial";
        DeckleVisionSource.Log.InterfaceCaptureCompleted(
            _workId, outcome, Captured, Failed, _clock.ElapsedMilliseconds);
    }

    public static IReadOnlyList<nint> VisibleWindows() => WindowSnapshotInterop.VisibleWindowsOfThisProcess();

    public static string TitleOf(nint hwnd) => WindowSnapshotInterop.GetTitle(hwnd);

    private static string RelativeToDataRoot(string path) => Path.GetRelativePath(AppPaths.UserDataRoot, path);
}
