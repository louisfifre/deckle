using System.Collections.Concurrent;
using System.Diagnostics;

namespace Deckle.Movies;

// The films of the added folders and what their files declare, kept while the
// process runs. A reading is keyed by the film's full path together with its
// last write time and length, so switching page rereads nothing and a file
// changed on disk is read again. Nothing is written to disk: the app keeps no
// state per film, and a restart reads the heads again.
public sealed class FilmLibrary
{
    // Four reads at once: enough to hide the disk's latency on a library of
    // hundreds of films without starving the window's own work.
    private const int ConcurrentReads = 4;

    private readonly ConcurrentDictionary<string, CachedReading> _readings = new(FolderPathsComparer);
    private readonly SemaphoreSlim _reads = new(ConcurrentReads);

    private static StringComparer FolderPathsComparer => Deckle.Core.FolderPaths.Comparer;

    public Task<FilmShelf> ListFolderAsync(FilmFolder folder, CancellationToken ct) =>
        Task.Run(() => ListAsync("folder", [folder], ct), ct);

    // Lists every folder and keeps each film once when added folders nest: a
    // film then belongs to the deepest folder that holds it.
    public Task<FilmShelf> ListAllAsync(IReadOnlyList<FilmFolder> folders, CancellationToken ct) =>
        Task.Run(() => ListAsync("all", folders, ct), ct);

    private async Task<FilmShelf> ListAsync(string scope, IReadOnlyList<FilmFolder> folders, CancellationToken ct)
    {
        long started = Stopwatch.GetTimestamp();

        var unreachable = new List<FilmFolder>();
        var ownerOf = new Dictionary<string, FilmFolder>(FolderPathsComparer);
        foreach (FilmFolder folder in folders)
        {
            ct.ThrowIfCancellationRequested();
            FilmFolderListing listing = FilmFinder.List(folder.Path, ct);
            if (listing.Reach != FolderReach.Reachable)
            {
                unreachable.Add(folder);
                continue;
            }
            foreach (string film in listing.Films)
            {
                if (!ownerOf.TryGetValue(film, out FilmFolder? owner) || folder.Path.Length > owner.Path.Length)
                    ownerOf[film] = folder;
            }
        }

        FilmEntry[] entries = await Task.WhenAll(ownerOf.Select(pair =>
            // On the pool, so the reads overlap up to the semaphore's count
            // instead of running one after the other on this thread.
            Task.Run(() => ReadEntryAsync(pair.Key, pair.Value, ct), ct)));
        Array.Sort(entries, (a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(
            FilmSummary.DisplayName(a), FilmSummary.DisplayName(b)));

        int unreadable = entries.Count(e => !e.Reading.Succeeded);
        DeckleMoviesSource.Log.FilmsListed(scope, folders.Count, entries.Length, unreadable, unreachable.Count,
            (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return new FilmShelf(entries, unreachable);
    }

    private async Task<FilmEntry> ReadEntryAsync(string path, FilmFolder folder, CancellationToken ct)
    {
        await _reads.WaitAsync(ct);
        try
        {
            return new FilmEntry(path, folder.Path, ReadCached(path));
        }
        finally
        {
            _reads.Release();
        }
    }

    private FilmReading ReadCached(string path)
    {
        var info = new FileInfo(path);
        // A file that vanished since the listing is not cached: the reader says why.
        if (!info.Exists) return FilmReader.Read(path);

        DateTime written = info.LastWriteTimeUtc;
        long length = info.Length;
        if (_readings.TryGetValue(path, out CachedReading? cached) && cached.Written == written && cached.Length == length)
            return cached.Reading;

        FilmReading reading = FilmReader.Read(path);
        _readings[path] = new CachedReading(written, length, reading);
        return reading;
    }

    private sealed record CachedReading(DateTime Written, long Length, FilmReading Reading);
}
