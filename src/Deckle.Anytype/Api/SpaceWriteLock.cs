using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Deckle.Anytype;

public sealed class SpaceWriteLock
{
    private const string FileName = "write.lock";

    private static readonly TimeSpan InitialBackoff = TimeSpan.FromMilliseconds(25);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromMilliseconds(200);

    private readonly string _path;

    public SpaceWriteLock(string moduleDirectory)
    {
        _path = Path.Combine(moduleDirectory, FileName);
    }

    public async Task<IDisposable> AcquireAsync(
        string operation, string target, CancellationToken ct = default)
    {
        TimeSpan backoff = InitialBackoff;
        long t0 = Stopwatch.GetTimestamp();
        bool waited = false;

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                var handle = new FileStream(
                    _path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

                if (waited)
                    DeckleAnytypeSource.Log.SpaceWriteContended(
                        operation, target, Stopwatch.GetElapsedTime(t0).TotalMilliseconds);

                return handle;
            }
            catch (IOException ex) when (IsHeldByAnotherWriter(ex))
            {
                waited = true;
                await Task.Delay(backoff, ct).ConfigureAwait(false);
                backoff = TimeSpan.FromMilliseconds(
                    Math.Min(backoff.TotalMilliseconds * 2, MaxBackoff.TotalMilliseconds));
            }
        }
    }

    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;

    private static bool IsHeldByAnotherWriter(IOException ex) =>
        (ex.HResult & 0xFFFF) is ErrorSharingViolation or ErrorLockViolation;
}
