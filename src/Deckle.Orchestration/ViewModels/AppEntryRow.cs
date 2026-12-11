using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Runtime.InteropServices.WindowsRuntime;
using Deckle.Catalog;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Deckle.Orchestration;

public sealed partial class AppEntryRow : ObservableObject
{
    private readonly Action<AppEntryRow, bool> _onEnabledChanged;
    private readonly Action<AppEntryRow, AppKind> _onKindChanged;
    private readonly Action<AppEntryRow> _onRemoved;
    private readonly Action<AppEntryRow, string, HdrRule> _onHdrChanged;

    private Dictionary<string, HdrRule> _hdrRules = new(StringComparer.OrdinalIgnoreCase);

    private bool _syncing;

    private readonly ExecutableIconCache _icons;

    private CancellationTokenSource? _iconLoad;

    public string Id { get; }

    public string DisplayName { get; }

    public string RemoveName => OrchestrationText.Format(
        "OrchestrationPage_RemoveButton_NameFormat", DisplayName);

    [ObservableProperty]
    public partial string? Description { get; set; }

    [ObservableProperty]
    public partial string? ExecutablePath { get; set; }

    [ObservableProperty]
    public partial bool Enabled { get; set; }

    [ObservableProperty]
    public partial int KindIndex { get; set; }

    [ObservableProperty]
    public partial IconElement? HeaderIcon { get; set; }

    public ObservableCollection<object> Items { get; } = new();

    public AppEntryRow(
        AppEntry entry,
        Action<AppEntryRow, bool> onEnabledChanged,
        Action<AppEntryRow, AppKind> onKindChanged,
        Action<AppEntryRow> onRemoved,
        Action<AppEntryRow, string, HdrRule> onHdrChanged,
        ExecutableIconCache icons)
    {
        _icons = icons;
        Id = entry.Id;
        DisplayName = entry.DisplayName;
        _onEnabledChanged = onEnabledChanged;
        _onKindChanged = onKindChanged;
        _onRemoved = onRemoved;
        _onHdrChanged = onHdrChanged;
        Items.Add(new EntryKindItem(this));
        Items.Add(new EntryExecutableItem(this));
        Apply(entry);
    }

    internal void SetMonitors(IReadOnlyList<DisplayTarget> monitors)
    {
        for (int i = Items.Count - 1; i >= 0; i--)
            if (Items[i] is MonitorHdrRow) Items.RemoveAt(i);

        foreach (DisplayTarget monitor in monitors)
        {
            HdrRule rule = _hdrRules.GetValueOrDefault(monitor.GdiDeviceName, HdrRule.Leave);
            Items.Add(new MonitorHdrRow(monitor.GdiDeviceName, monitor.FriendlyName, rule, OnMonitorRuleChanged));
        }
    }

    private void OnMonitorRuleChanged(MonitorHdrRow monitor, HdrRule rule)
    {
        if (rule == HdrRule.Leave) _hdrRules.Remove(monitor.Device);
        else _hdrRules[monitor.Device] = rule;
        _onHdrChanged(this, monitor.Device, rule);
    }

    public void Apply(AppEntry entry)
    {
        _syncing = true;
        try
        {
            if (!string.Equals(ExecutablePath, entry.ExecutablePath, StringComparison.OrdinalIgnoreCase)
                || (HeaderIcon is null && _iconLoad is null))
                LoadIcon(entry.ExecutablePath);
            ExecutablePath = entry.ExecutablePath;
            Description = entry.ExecutablePath ?? entry.InstallDirectory;
            Enabled = entry.Enabled;
            KindIndex = (int)entry.Kind;
            _hdrRules = new Dictionary<string, HdrRule>(entry.Rules.HdrByMonitor, StringComparer.OrdinalIgnoreCase);
            foreach (MonitorHdrRow monitor in Items.OfType<MonitorHdrRow>())
                monitor.Apply(_hdrRules.GetValueOrDefault(monitor.Device, HdrRule.Leave));
        }
        finally
        {
            _syncing = false;
        }
    }

    private async void LoadIcon(string? path)
    {
        _iconLoad?.Cancel();
        _iconLoad?.Dispose();
        _iconLoad = null;
        HeaderIcon = null;
        if (path is null) return;

        var load = _iconLoad = new CancellationTokenSource();
        try
        {
            ExecutableIcon? icon = await _icons.GetAsync(path, load.Token);
            if (icon is null || load.IsCancellationRequested) return;

            var bitmap = new WriteableBitmap(icon.Width, icon.Height);
            icon.Bgra.CopyTo(bitmap.PixelBuffer);
            HeaderIcon = new ImageIcon { Source = bitmap };
        }
        catch (OperationCanceledException)
        {
        }
    }

    partial void OnEnabledChanged(bool value)
    {
        if (_syncing) return;
        _onEnabledChanged(this, value);
    }

    partial void OnKindIndexChanged(int value)
    {
        if (value < 0) return;
        var kind = (AppKind)value;
        if (_syncing) return;
        _onKindChanged(this, kind);
    }

    [RelayCommand]
    private void Remove() => _onRemoved(this);
}
