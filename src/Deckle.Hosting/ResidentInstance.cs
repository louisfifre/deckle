using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Hosting;

public sealed class ResidentInstance : IDisposable
{
    private Mutex? _mutex;

    private ResidentInstance(Mutex mutex, bool abandoned)
    {
        _mutex = mutex;
        Abandoned = abandoned;
    }

    public bool Abandoned { get; }

    public static ResidentInstance? TryAcquire(AppIdentity identity, out string? failure) =>
        TryAcquire(() => new Mutex(initiallyOwned: false, identity.ResidentMutexName), out failure);

    public static ResidentInstance? TryAcquire(AppIdentity identity) =>
        TryAcquire(identity, out _);

    internal static ResidentInstance? TryAcquire(Func<Mutex> create, out string? failure)
    {
        failure = null;

        Mutex mutex;
        try { mutex = create(); }
        catch (Exception ex) when (ex is UnauthorizedAccessException
                                       or IOException
                                       or WaitHandleCannotBeOpenedException)
        {
            failure = ExceptionTypeName.Of(ex);
            return null;
        }

        try
        {
            if (!mutex.WaitOne(0))
            {
                mutex.Dispose();
                return null;
            }
            return new ResidentInstance(mutex, abandoned: false);
        }
        catch (AbandonedMutexException)
        {
            return new ResidentInstance(mutex, abandoned: true);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            mutex.Dispose();
            failure = ExceptionTypeName.Of(ex);
            return null;
        }
    }
    public ApplicationException? Release()
    {
        Mutex? mutex = _mutex;
        _mutex = null;
        if (mutex is null) return null;

        try
        {
            mutex.ReleaseMutex();
            return null;
        }
        catch (ApplicationException ex)
        {
            return ex;
        }
        finally
        {
            mutex.Dispose();
        }
    }

    public void Dispose() => Release();
}
