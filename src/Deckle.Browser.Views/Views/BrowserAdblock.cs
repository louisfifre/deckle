using System.Diagnostics;
using Deckle.Browser.Adblock;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Browser.Views;

public static class BrowserAdblock
{
    private static readonly object Gate = new();
    private static readonly TaskCompletionSource<bool> Settled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static AdblockEngine? _engine;
    private static bool _started;
    private static bool _pinned;
    private static CancellationTokenSource? _cancel;

    public static AdblockEngine? Engine
    {
        get { lock (Gate) return _suspended ? null : _engine; }
    }

    public static bool SuspendedForReview
    {
        get { lock (Gate) return _suspended; }
        set { lock (Gate) _suspended = value; }
    }

    private static bool _suspended;

    public static (int Rules, long Milliseconds) LastBuild { get; private set; }

    public static Func<string, Task<string?>>? Converter { get; set; }

    public static string FiltersDirectory => Path.Combine(AppPaths.GetModuleDirectory("browser"), "Filters");

    public static Task<bool> Ready => Settled.Task;

    public static void Start()
    {
        lock (Gate)
        {
            if (_started || _pinned) return;
            _started = true;
            _cancel = new CancellationTokenSource();
        }
        CancellationToken token = _cancel!.Token;
        _ = Task.Run(() => LoadAsync(token), token);
    }

    public static void UseEngine(AdblockEngine engine)
    {
        AdblockEngine? old;
        lock (Gate)
        {
            _pinned = true;
            _cancel?.Cancel();
            old = _engine;
            _engine = engine;
        }
        old?.Dispose();
        Settled.TrySetResult(false);
    }

    private static async Task LoadAsync(CancellationToken token)
    {
        try
        {
            string folder = FiltersDirectory;
            Directory.CreateDirectory(folder);

            Build(folder);

            bool allFresh = true;
            bool convertedNew = false;
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
            bool fetchedAny = false;
            DateTimeOffset now = DateTimeOffset.UtcNow;
            foreach (FilterLists.Source source in FilterLists.All)
            {
                token.ThrowIfCancellationRequested();
                string path = Path.Combine(folder, source.FileName);
                bool present = File.Exists(path);
                if (present && !FilterLists.IsStale(File.GetLastWriteTimeUtc(path), now)) continue;
                if (await FilterDownload.FetchAsync(http, source, path, DeckleBrowserViewsSource.Log.AdblockListFailed, token)) fetchedAny = true;
                else if (!present) allFresh = false;
            }

            try { convertedNew = await RefreshUboResourcesAsync(http, folder, token); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                DeckleBrowserViewsSource.Log.UboResourcesFailed("prepare", ExceptionTypeName.Of(ex));
            }

            if (fetchedAny || convertedNew) Build(folder);
            Settled.TrySetResult(allFresh);
        }
        catch (OperationCanceledException)
        {
            Settled.TrySetResult(false);
        }
        catch (Exception ex)
        {
            DeckleBrowserViewsSource.Log.AdblockBuildFailed(ExceptionTypeName.Of(ex));
            Settled.TrySetResult(false);
        }
    }

    private static bool Build(string folder)
    {
        var clock = Stopwatch.StartNew();
        var text = new System.Text.StringBuilder();
        var trusted = new System.Text.StringBuilder();
        int rules = 0;
        foreach (FilterLists.Source list in FilterLists.Lists)
        {
            string path = Path.Combine(folder, list.FileName);
            if (!File.Exists(path)) continue;
            System.Text.StringBuilder into = list.Trusted ? trusted : text;
            foreach (string line in File.ReadLines(path))
            {
                into.Append(line).Append('\n');
                if (line.Length > 0 && line[0] != '!' && line[0] != '[') rules++;
            }
        }
        if (rules == 0) return false;

        AdblockEngine engine = AdblockEngine.Create(text.ToString(), trusted.ToString());
        string brave = Path.Combine(folder, FilterLists.Resources.FileName);
        string modules = Path.Combine(folder, FilterLists.UboFolderName, UboRelease.TagFileName);
        string tag = File.Exists(modules) ? File.ReadAllText(modules).Trim() : FilterLists.UboTag;
        string ubo = Path.Combine(folder, FilterLists.UboConvertedFileName(tag));
        string braveJson = File.Exists(brave) ? File.ReadAllText(brave) : "[]";
        string uboJson = File.Exists(ubo) ? File.ReadAllText(ubo) : "[]";
        if (File.Exists(brave) || File.Exists(ubo)) engine.UseResources(ResourceMerge.Merge(uboJson, braveJson));

        AdblockEngine? old;
        lock (Gate)
        {
            if (_pinned)
            {
                engine.Dispose();
                return false;
            }
            old = _engine;
            _engine = engine;
        }
        old?.Dispose();
        LastBuild = (rules, clock.ElapsedMilliseconds);
        DeckleBrowserViewsSource.Log.AdblockEngineBuilt(rules, clock.ElapsedMilliseconds);
        return true;
    }

    private static async Task<bool> RefreshUboResourcesAsync(HttpClient http, string folder, CancellationToken token)
    {
        Func<string, Task<string?>>? convert = Converter;
        if (convert is null) return false;
        UboRefreshOutcome outcome = await UboRelease.RefreshAsync(
            http, folder, DateTimeOffset.UtcNow, convert, token, DeckleBrowserViewsSource.Log.AdblockListFailed);
        string kind = outcome.Kind switch
        {
            UboRefreshKind.Current => "current",
            UboRefreshKind.Refreshed => "refreshed",
            UboRefreshKind.First => "first",
            _ => "failed",
        };
        DeckleBrowserViewsSource.Log.UboReleaseChecked(outcome.Tag, kind);
        if (outcome.Kind == UboRefreshKind.Failed) DeckleBrowserViewsSource.Log.UboResourcesFailed("refresh", "failed");
        return outcome.Kind is UboRefreshKind.First or UboRefreshKind.Refreshed;
    }
}
