using CommunityToolkit.Mvvm.ComponentModel;

namespace Deckle.Shell.TaskbarCover;

public partial class TaskbarCoverViewModel : ObservableObject
{
    private bool _isSyncing;

    [ObservableProperty]
    public partial bool Enabled { get; set; }

    [ObservableProperty]
    public partial int ApproachDistanceDip { get; set; }

    public event Action<int>? ApproachDistancePreviewed;

    public TaskbarCoverViewModel() => Load();

    public void Load()
    {
        _isSyncing = true;
        try
        {
            TaskbarCoverSettings settings = TaskbarCoverSettingsService.Instance.Current;
            Enabled = settings.Enabled;
            ApproachDistanceDip = settings.ApproachDistanceDip;
        }
        finally
        {
            _isSyncing = false;
        }
    }

    partial void OnEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        TaskbarCoverSettingsService.Instance.Current.Enabled = value;
        TaskbarCoverSettingsService.Instance.Save();
    }

    partial void OnApproachDistanceDipChanged(int value)
    {
        if (_isSyncing) return;
        TaskbarCoverSettingsService.Instance.Current.ApproachDistanceDip = value;
        TaskbarCoverSettingsService.Instance.Save();
    }
}
