using System.Collections.Concurrent;
using System.Threading.Channels;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

/// <summary>One board to render: what the renderer opens Penpot's render page with.</summary>
public sealed record RenderJob(Guid Id, Guid FileId, Guid PageId, Guid ObjectId, string Board);

/// <summary>
/// Images of boards drawn by a renderer that runs elsewhere (a WebView2 on win-serv) and asks this
/// server for work. Penpot's render page is the only faithful drawing of a board, and it needs a
/// browser; no browser runs beside Penpot. The renderer never holds the Penpot token: its API calls
/// come back here, through the job, and this server adds the token (see RenderEndpoints).
/// </summary>
public sealed class RenderQueue(TimeProvider? clock = null) : IBoardImages
{
    /// <summary>A renderer that asked for work this recently is taken as running.</summary>
    public static readonly TimeSpan Freshness = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan PerBoard = TimeSpan.FromSeconds(45);

    private sealed record Pending(RenderJob Job, TaskCompletionSource<byte[]> Done);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Channel<Pending> _waiting = Channel.CreateUnbounded<Pending>();
    private readonly ConcurrentDictionary<Guid, Pending> _taken = new();
    private long _lastSeenTicks;

    public bool RendererIsRunning =>
        !_taken.IsEmpty || _clock.GetUtcNow().UtcTicks - Interlocked.Read(ref _lastSeenTicks) < Freshness.Ticks;

    public async Task<IReadOnlyList<(string Board, byte[] Png)>> ExportAsync(
        PenpotFile file, Guid pageId, IReadOnlyList<Guid> boardIds, CancellationToken ct)
    {
        if (!RendererIsRunning)
            throw new InvalidOperationException(
                "No renderer is running: the images of boards come from a renderer on win-serv, and it has not asked for work " +
                $"in the last {Freshness.TotalSeconds:0} s. Tell the person the image could not be made; drawing still works.");

        var objects = file.Objects(pageId);
        var pending = boardIds.Select(id => new Pending(
            new RenderJob(Guid.NewGuid(), file.Id, pageId, id,
                objects.TryGetValue(id, out var shape) ? Workspace.Str(shape["name"]) ?? "" : ""),
            new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously))).ToList();
        // Boards already waiting, and the one being drawn, go first: the wait counts them too.
        var ahead = (_waiting.Reader.CanCount ? _waiting.Reader.Count : 0) + 1;
        foreach (var p in pending) await _waiting.Writer.WriteAsync(p, ct);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var limit = PerBoard * (pending.Count + ahead);
        timeout.CancelAfter(limit);
        try
        {
            var result = new List<(string, byte[])>();
            foreach (var p in pending) result.Add((p.Job.Board, await p.Done.Task.WaitAsync(timeout.Token)));
            return result;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException(
                $"The renderer did not send the images within {limit.TotalSeconds:0} s: " +
                "tell the person the image could not be made; drawing still works.");
        }
        finally
        {
            foreach (var p in pending)
            {
                _taken.TryRemove(p.Job.Id, out _);
                p.Done.TrySetCanceled(CancellationToken.None);
            }
        }
    }

    /// <summary>The next board to render, waiting up to wait for one; null when none came.</summary>
    public async Task<RenderJob?> NextAsync(TimeSpan wait, CancellationToken ct)
    {
        Seen();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(wait);
        try
        {
            while (true)
            {
                var p = await _waiting.Reader.ReadAsync(cts.Token);
                if (p.Done.Task.IsCompleted) continue; // its caller gave up
                _taken[p.Job.Id] = p;
                return p.Job;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            Seen();
        }
    }

    /// <summary>The job a renderer holds now, or null when it is unknown, finished or abandoned.</summary>
    public RenderJob? Taken(Guid jobId) => _taken.TryGetValue(jobId, out var p) ? p.Job : null;

    public bool Complete(Guid jobId, byte[] png)
    {
        Seen();
        return _taken.TryRemove(jobId, out var p) && p.Done.TrySetResult(png);
    }

    public bool Fail(Guid jobId, string reason)
    {
        Seen();
        return _taken.TryRemove(jobId, out var p) && p.Done.TrySetException(new InvalidOperationException(
            $"The renderer could not draw the board {Workspace.Q(p.Job.Board)}: {reason}. Tell the person; drawing still works."));
    }

    private void Seen() => Interlocked.Exchange(ref _lastSeenTicks, _clock.GetUtcNow().UtcTicks);
}
