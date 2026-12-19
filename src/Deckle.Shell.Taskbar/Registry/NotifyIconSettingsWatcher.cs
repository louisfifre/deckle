using Deckle.Diagnostics;
using Microsoft.Win32;
using static Deckle.Shell.Taskbar.TaskbarNativeMethods;

namespace Deckle.Shell.Taskbar;

internal sealed class NotifyIconSettingsWatcher : IDisposable
{
    public static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(200);

    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(2);

    private readonly string _rootPath;
    private readonly Action _changed;
    private readonly Action<NotifyIconSettingsWatcher>? _lost;
    private readonly ManualResetEvent _stop = new(false);
    private readonly ManualResetEventSlim _started = new(false);
    private readonly Thread _thread;
    private volatile bool _watching;
    private bool _disposed;

    public NotifyIconSettingsWatcher(string rootPath, Action changed, Action<NotifyIconSettingsWatcher>? lost = null)
    {
        _rootPath = rootPath;
        _changed = changed;
        _lost = lost;
        _thread = new Thread(Run) { IsBackground = true, Name = "Deckle tray icon watcher" };
        _thread.Start();
        _started.Wait(_stopTimeout);
    }

    public bool IsWatching => _watching;

    private void Run()
    {
        DeckleShellTaskbarSource.Log.TrayWatcherStateChanged("started");
        try
        {
            using RegistryKey? root = Registry.CurrentUser.OpenSubKey(_rootPath);
            if (root is null)
            {
                Fail("open", "key-missing");
                return;
            }

            using var change = new AutoResetEvent(false);
            WaitHandle[] handles = [_stop, change];
            bool armed = false;

            while (true)
            {
                if (!Arm(root, change, ref armed)) return;
                _watching = true;
                _started.Set();
                if (WaitHandle.WaitAny(handles) == 0) return;
                armed = false;

                while (true)
                {
                    if (!Arm(root, change, ref armed)) return;
                    int signalled = WaitHandle.WaitAny(handles, Debounce);
                    if (signalled == 0) return;
                    if (signalled == WaitHandle.WaitTimeout) break;
                    armed = false;
                }

                try
                {
                    _changed();
                }
                catch (Exception ex)
                {
                    DeckleShellTaskbarSource.Log.TrayWatcherStateChanged("callback_failed:" + ExceptionTypeName.Of(ex));
                }
            }
        }
        catch (Exception ex)
        {
            Fail("watch", ExceptionTypeName.Of(ex));
        }
        finally
        {
            bool wasWatching = _watching;
            _watching = false;
            _started.Set();
            DeckleShellTaskbarSource.Log.TrayWatcherStateChanged("stopped");
            if (wasWatching && !_stop.WaitOne(0)) _lost?.Invoke(this);
        }
    }

    private bool Arm(RegistryKey root, AutoResetEvent change, ref bool armed)
    {
        if (armed) return true;
        int error = RegNotifyChangeKeyValue(
            root.Handle,
            bWatchSubtree: true,
            REG_NOTIFY_CHANGE_NAME | REG_NOTIFY_CHANGE_LAST_SET,
            change.SafeWaitHandle,
            fAsynchronous: true);
        if (error != ERROR_SUCCESS)
        {
            Fail("arm", error.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return false;
        }
        armed = true;
        return true;
    }

    private static void Fail(string step, string error)
    {
        DeckleShellTaskbarSource.Log.TrayWatcherFailed(step, error);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stop.Set();
        bool ended = Thread.CurrentThread != _thread && _thread.Join(_stopTimeout);
        if (ended)
        {
            _stop.Dispose();
            _started.Dispose();
        }
    }
}
