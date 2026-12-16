namespace Deckle.Lighting.Ambient;

internal enum AmbientPreviewProblem
{
    None,

    ScanFailed,

    NoFrames,
}

internal static class AmbientPreviewHealth
{
    public static readonly TimeSpan NoFrameGrace = TimeSpan.FromSeconds(3);

    public static AmbientPreviewProblem Classify(bool scanFailed, bool capturing, TimeSpan sinceLastFrame)
    {
        if (scanFailed) return AmbientPreviewProblem.ScanFailed;
        if (capturing && sinceLastFrame >= NoFrameGrace) return AmbientPreviewProblem.NoFrames;
        return AmbientPreviewProblem.None;
    }
}

internal static class AmbientPreviewZones
{
    public static IReadOnlySet<LightZone> Used(
        IReadOnlyDictionary<string, LightZone> assignments,
        IReadOnlyCollection<string>? runLightIds = null)
    {
        var used = new HashSet<LightZone>();
        foreach (var (id, zone) in assignments)
        {
            if (zone == LightZone.None) continue;
            if (runLightIds is not null && !runLightIds.Contains(id)) continue;
            used.Add(zone);
        }
        return used;
    }
}

internal static class AmbientScanRelease
{
    public static async Task<(bool Completed, Exception? Failure)> RunBoundedAsync(
        Func<Task<Exception?>> release, TimeSpan limit)
    {
        var task = Task.Run(release);
        var first = await Task.WhenAny(task, Task.Delay(limit)).ConfigureAwait(false);
        if (!ReferenceEquals(first, task))
        {
            _ = task.ContinueWith(
                static t => _ = t.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            return (false, null);
        }

        return (true, await task.ConfigureAwait(false));
    }
}
