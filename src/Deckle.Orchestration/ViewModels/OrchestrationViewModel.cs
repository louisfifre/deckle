using System.Collections.ObjectModel;

namespace Deckle.Orchestration;

public sealed class OrchestrationViewModel
{
    private static OrchestrationSettingsService Service => OrchestrationSettingsService.Instance;

    public ObservableCollection<AppEntryRow> Entries { get; } = new();

    public ObservableCollection<ScanFolderRow> ScanFolders { get; } = new();

    private IReadOnlyList<DisplayTarget> _hdrMonitors = [];

    public OrchestrationViewModel() => Load();

    public void Load()
    {
        Entries.Clear();
        foreach (AppEntry entry in Service.Current.Entries
                     .OrderBy(e => e.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            Entries.Add(CreateRow(entry));

        ScanFolders.Clear();
        foreach (string folder in Service.Current.ScanFolders)
            ScanFolders.Add(new ScanFolderRow(folder, OnFolderRemoved));
    }

    public async Task<ScanResult> ScanAsync()
    {
        ScanResult result = await Task.Run(() => RegistryScan.Run(Service));
        Load();
        return result;
    }

    public bool AddFolder(string path)
    {
        string trimmed = Path.TrimEndingDirectorySeparator(path);
        if (ScanFolders.Any(f => string.Equals(f.Path, trimmed, StringComparison.OrdinalIgnoreCase)))
            return false;

        ScanFolders.Add(new ScanFolderRow(trimmed, OnFolderRemoved));
        SaveFolders();
        return true;
    }

    private void OnFolderRemoved(ScanFolderRow row)
    {
        ScanFolders.Remove(row);
        SaveFolders();
    }

    private void SaveFolders() =>
        Service.SetScanFolders(ScanFolders.Select(f => f.Path).ToList());

    public IReadOnlyList<AppEntry> Snapshot() => Service.Current.Entries;

    public bool AddExecutable(string path)
    {
        string processName = AppMatcher.NormalizeProcessName(path);
        return Add(new AppEntry
        {
            DisplayName = AppDisplayName.For(path, windowTitle: null, processName),
            Kind = AppKind.App,
            Source = AppSource.Manual,
            ExecutablePath = path,
            ProcessName = processName,
        });
    }

    public bool AddRunning(RunningApp app)
    {
        return Add(new AppEntry
        {
            DisplayName = app.DisplayName,
            Kind = AppKind.App,
            Source = AppSource.RunningProcess,
            ExecutablePath = app.ExecutablePath,
            ProcessName = AppMatcher.NormalizeProcessName(app.ProcessName),
        });
    }

    public bool ChangeExecutable(AppEntryRow row, string path)
    {
        var candidate = new AppEntry { ExecutablePath = path };
        var others = Service.Current.Entries.Where(e => e.Id != row.Id).ToList();
        if (AppMatcher.IsDuplicate(others, candidate)) return false;

        Service.UpdateEntry(row.Id, entry =>
        {
            entry.ExecutablePath = path;
            entry.ProcessName = AppMatcher.NormalizeProcessName(path);
        });
        Refresh(row);
        return true;
    }

    public bool IsListed(AppEntry candidate)
    {
        var entries = Service.Current.Entries;
        if (AppMatcher.IsDuplicate(entries, candidate)) return true;
        return candidate.ExecutablePath is null
            && entries.Any(e => e.ExecutablePath is null
                && e.InstallDirectory is null
                && string.Equals(e.ProcessName, candidate.ProcessName, StringComparison.OrdinalIgnoreCase));
    }

    private bool Add(AppEntry entry)
    {
        if (IsListed(entry) || !Service.AddEntry(entry)) return false;

        int index = 0;
        while (index < Entries.Count
               && StringComparer.CurrentCultureIgnoreCase.Compare(Entries[index].DisplayName, entry.DisplayName) <= 0)
            index++;
        Entries.Insert(index, CreateRow(entry));
        return true;
    }

    internal void SetMonitors(IReadOnlyList<DisplayTarget> targets)
    {
        _hdrMonitors = targets
            .Where(t => t.HdrSupported)
            .DistinctBy(t => t.GdiDeviceName, StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t.GdiDeviceName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        foreach (AppEntryRow row in Entries) row.SetMonitors(_hdrMonitors);
    }

    private AppEntryRow CreateRow(AppEntry entry)
    {
        var row = new AppEntryRow(entry, OnRowEnabledChanged, OnRowKindChanged, OnRowRemoved, OnRowHdrChanged,
            ExecutableIconCache.Shared);
        row.SetMonitors(_hdrMonitors);
        return row;
    }

    private static void OnRowHdrChanged(AppEntryRow row, string device, HdrRule rule) =>
        Service.UpdateEntry(row.Id, entry =>
        {
            if (rule == HdrRule.Leave) entry.Rules.HdrByMonitor.Remove(device);
            else entry.Rules.HdrByMonitor[device] = rule;
        });

    private void Refresh(AppEntryRow row)
    {
        AppEntry? stored = Service.Current.Entries.Find(e => e.Id == row.Id);
        if (stored is not null) row.Apply(stored);
    }

    private static void OnRowEnabledChanged(AppEntryRow row, bool enabled) =>
        Service.UpdateEntry(row.Id, entry => entry.Enabled = enabled);

    private static void OnRowKindChanged(AppEntryRow row, AppKind kind) =>
        Service.UpdateEntry(row.Id, entry => entry.Kind = kind);

    private void OnRowRemoved(AppEntryRow row)
    {
        Service.RemoveEntry(row.Id);
        Entries.Remove(row);
    }
}
