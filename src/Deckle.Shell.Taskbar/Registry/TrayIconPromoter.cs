using System.Security;
using Deckle.Diagnostics;

namespace Deckle.Shell.Taskbar;

public sealed class TrayIconPromoter : IDisposable
{
    public const string DefaultRootPath = @"Control Panel\NotifyIconSettings";

    public const string NudgeVariable = "DECKLE_TASKBAR_TRAY_NUDGE";

    private static readonly Lazy<TrayIconPromoter> _instance = new(() => new TrayIconPromoter(
        DefaultRootPath, NudgeFromEnvironment(), new TraySnapshotStore(TraySnapshotStore.DefaultPath)));

    public static TrayIconPromoter Instance => _instance.Value;

    private readonly object _gate = new();
    private readonly NotifyIconSettingsKey _key;
    private readonly TraySnapshotStore _snapshot;
    private NotifyIconSettingsWatcher? _watcher;
    private bool _hasLastOutcome;
    private TrayOutcome _lastOutcome;
    private bool _active;
    private bool _failing;
    private bool _disposed;

    internal TrayIconPromoter(string rootPath, bool nudgeExplorer, TraySnapshotStore snapshot)
    {
        _key = new NotifyIconSettingsKey(rootPath, nudgeExplorer);
        _snapshot = snapshot;
    }

    public static bool NudgeFromEnvironment() =>
        Environment.GetEnvironmentVariable(NudgeVariable)?.Trim() != "0";

    public TrayOutcome? LastOutcome
    {
        get
        {
            lock (_gate) return _hasLastOutcome ? _lastOutcome : null;
        }
    }

    public event Action? OutcomeChanged;

    public TrayOutcome Apply(string trigger)
    {
        TrayOutcome outcome;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            outcome = ApplyLocked(trigger);
        }
        Publish(outcome);
        return outcome;
    }

    private TrayOutcome ApplyLocked(string trigger)
    {
        try
        {
            if (_watcher is { IsWatching: false } dead)
            {
                _watcher = null;
                dead.Dispose();
            }
            _watcher ??= StartWatcher();

            IReadOnlyDictionary<string, uint?>? current = _key.ReadPromotions();
            if (current is null)
            {
                PassFailed(trigger, "key-missing");
                return TrayOutcome.KeyMissing;
            }

            string snapshot = "kept";
            if (_snapshot.IsEmpty && current.Count > 0)
            {
                _snapshot.Record(current);
                snapshot = "taken";
            }

            int promoted = Promote(current);
            if (!_active)
            {
                _active = true;
                DeckleShellTaskbarSource.Log.TrayPromotionStarted();
                DeckleShellTaskbarSource.Log.TrayPromotionStartedDetail(trigger, current.Count, promoted, snapshot);
            }
            else if (promoted > 0)
            {
                DeckleShellTaskbarSource.Log.TrayIconsPromotedDetail(trigger, promoted, current.Count);
            }

            if (!_watcher.IsWatching)
            {
                PassFailed(trigger, "watcher-stopped");
                return TrayOutcome.Failed;
            }
            Recovered();
            return TrayOutcome.Applied;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
        {
            PassFailed(trigger, ExceptionTypeName.Of(ex));
            return TrayOutcome.PermissionDenied;
        }
        catch (IOException ex)
        {
            PassFailed(trigger, ExceptionTypeName.Of(ex));
            return TrayOutcome.Failed;
        }
    }

    public TrayOutcome Restore()
    {
        StopWatching();
        TrayOutcome outcome;
        lock (_gate)
        {
            outcome = RestoreLocked();
        }
        Publish(outcome == TrayOutcome.Applied ? null : outcome);
        return outcome;
    }

    private TrayOutcome RestoreLocked()
    {
        try
        {
            IReadOnlyDictionary<string, uint?>? current = _key.ReadPromotions();
            if (current is null)
            {
                Finish(written: 0, icons: 0);
                return TrayOutcome.Applied;
            }

            if (_snapshot.IsEmpty)
            {
                Finish(written: 0, icons: current.Count);
                return TrayOutcome.Applied;
            }

            int written = 0;
            foreach (TrayIconRestoreStep step in TrayIconPromotion.PlanRestore(_snapshot.Entries(), current))
            {
                if (_key.Write(step.Subkey, step.Value)) written++;
            }
            _snapshot.Clear();
            Finish(written, current.Count);
            return TrayOutcome.Applied;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
        {
            PassFailed("restore", ExceptionTypeName.Of(ex));
            return TrayOutcome.PermissionDenied;
        }
        catch (IOException ex)
        {
            PassFailed("restore", ExceptionTypeName.Of(ex));
            return TrayOutcome.Failed;
        }
    }

    private void Finish(int written, int icons)
    {
        if (_active)
        {
            _active = false;
            DeckleShellTaskbarSource.Log.TrayPromotionStopped();
            DeckleShellTaskbarSource.Log.TrayPromotionStoppedDetail(written, icons);
        }
        Recovered();
    }

    private void OnKeyChanged()
    {
        TrayOutcome outcome;
        lock (_gate)
        {
            if (_watcher is null || _disposed) return;
            try
            {
                IReadOnlyDictionary<string, uint?>? current = _key.ReadPromotions();
                if (current is null) return;
                int promoted = Promote(current);
                if (promoted > 0) DeckleShellTaskbarSource.Log.TrayIconsPromotedDetail("watcher", promoted, current.Count);
                Recovered();
                outcome = TrayOutcome.Applied;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
            {
                PassFailed("watcher", ExceptionTypeName.Of(ex));
                outcome = TrayOutcome.PermissionDenied;
            }
            catch (Exception ex)
            {
                PassFailed("watcher", ExceptionTypeName.Of(ex));
                outcome = TrayOutcome.Failed;
            }
        }
        Publish(outcome);
    }

    private NotifyIconSettingsWatcher StartWatcher() => new(_key.RootPath, OnKeyChanged, OnWatcherLost);

    private void OnWatcherLost(NotifyIconSettingsWatcher lost) =>
        ThreadPool.QueueUserWorkItem(_ => RestartWatcher(lost));

    private void RestartWatcher(NotifyIconSettingsWatcher lost)
    {
        lock (_gate)
        {
            if (_disposed || _watcher != lost) return;
            DeckleShellTaskbarSource.Log.TrayWatcherStateChanged("restarting");
            lost.Dispose();
            _watcher = StartWatcher();
        }
        OnKeyChanged();
    }

    private int Promote(IReadOnlyDictionary<string, uint?> current)
    {
        int promoted = 0;
        foreach (string subkey in TrayIconPromotion.SubkeysToPromote(current))
        {
            if (_key.Write(subkey, TrayIconPromotion.Promoted)) promoted++;
        }
        return promoted;
    }

    private void PassFailed(string trigger, string error)
    {
        if (_failing) return;
        _failing = true;
        DeckleShellTaskbarSource.Log.TrayPassFailed(trigger, error);
    }

    private void Recovered()
    {
        if (!_failing) return;
        _failing = false;
        DeckleShellTaskbarSource.Log.TrayPassRecovered();
    }

    private void Publish(TrayOutcome? outcome)
    {
        lock (_gate)
        {
            bool had = _hasLastOutcome;
            TrayOutcome previous = _lastOutcome;
            if (outcome is null)
            {
                if (!had) return;
                _hasLastOutcome = false;
            }
            else
            {
                if (had && previous == outcome) return;
                _lastOutcome = outcome.Value;
                _hasLastOutcome = true;
            }
        }
        OutcomeChanged?.Invoke();
    }

    private void StopWatching()
    {
        NotifyIconSettingsWatcher? watcher;
        lock (_gate)
        {
            watcher = _watcher;
            _watcher = null;
        }
        watcher?.Dispose();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        StopWatching();
    }
}
