using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Telemetry;

namespace Deckle.Diagnostics.Logging.Views;

public partial class DiagnosticsViewModel : ObservableObject
{
    private bool _isSyncing;

    [ObservableProperty] public partial bool DetailedLogs { get; set; }
    [ObservableProperty] public partial bool AmbientDetails { get; set; }
    [ObservableProperty] public partial bool TranscriptionDetails { get; set; }
    [ObservableProperty] public partial bool AutocorrectDetails { get; set; }
    [ObservableProperty] public partial bool InputDetails { get; set; }
    [ObservableProperty] public partial bool WindowingDetails { get; set; }
    [ObservableProperty] public partial bool LlmDetails { get; set; }

    [ObservableProperty] public partial bool ApplicationLogToDisk { get; set; }

    [ObservableProperty] public partial string TelemetryStorageDirectory { get; set; }

    partial void OnDetailedLogsChanged(bool value) => PushLogging(nameof(LoggingSettings.DetailedLogs), value);
    partial void OnAmbientDetailsChanged(bool value) => PushLogging(nameof(LoggingSettings.AmbientDetails), value);
    partial void OnTranscriptionDetailsChanged(bool value) => PushLogging(nameof(LoggingSettings.TranscriptionDetails), value);
    partial void OnAutocorrectDetailsChanged(bool value) => PushLogging(nameof(LoggingSettings.AutocorrectDetails), value);
    partial void OnInputDetailsChanged(bool value) => PushLogging(nameof(LoggingSettings.InputDetails), value);
    partial void OnWindowingDetailsChanged(bool value) => PushLogging(nameof(LoggingSettings.WindowingDetails), value);
    partial void OnLlmDetailsChanged(bool value) => PushLogging(nameof(LoggingSettings.LlmDetails), value);
    partial void OnApplicationLogToDiskChanged(bool value) => PushLogging(nameof(LoggingSettings.ApplicationLogToDisk), value);

    partial void OnTelemetryStorageDirectoryChanged(string value)
    {
        if (_isSyncing) return;
        PushTelemetry();
    }

    public DiagnosticsViewModel()
    {
        _isSyncing = true;
        Apply(new LoggingSettings(), new TelemetrySettings());
    }

    public void Load()
    {
        _isSyncing = true;
        try
        {
            Apply(LoggingSettingsService.Instance.Current,
                TelemetrySettingsService.Instance.Current);
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void Apply(LoggingSettings l, TelemetrySettings t)
    {
        DetailedLogs = l.DetailedLogs;
        AmbientDetails = l.AmbientDetails;
        TranscriptionDetails = l.TranscriptionDetails;
        AutocorrectDetails = l.AutocorrectDetails;
        InputDetails = l.InputDetails;
        WindowingDetails = l.WindowingDetails;
        LlmDetails = l.LlmDetails;
        ApplicationLogToDisk = l.ApplicationLogToDisk;
        TelemetryStorageDirectory = t.StorageDirectory;
    }

    private void PushLogging(string setting, object value)
    {
        if (_isSyncing) return;
        var l = LoggingSettingsService.Instance.Current;
        l.DetailedLogs = DetailedLogs;
        l.AmbientDetails = AmbientDetails;
        l.TranscriptionDetails = TranscriptionDetails;
        l.AutocorrectDetails = AutocorrectDetails;
        l.InputDetails = InputDetails;
        l.WindowingDetails = WindowingDetails;
        l.LlmDetails = LlmDetails;
        l.ApplicationLogToDisk = ApplicationLogToDisk;
        LoggingSettingsService.Instance.Save();
    }

    private void PushTelemetry()
    {
        var t = TelemetrySettingsService.Instance.Current;
        t.StorageDirectory = TelemetryStorageDirectory ?? "";
        TelemetrySettingsService.Instance.Save();
    }

    public void ResetLogsDefaults()
    {
        var l = new LoggingSettings();
        DetailedLogs = l.DetailedLogs;
        AmbientDetails = l.AmbientDetails;
        TranscriptionDetails = l.TranscriptionDetails;
        AutocorrectDetails = l.AutocorrectDetails;
        InputDetails = l.InputDetails;
        WindowingDetails = l.WindowingDetails;
        LlmDetails = l.LlmDetails;
        ApplicationLogToDisk = l.ApplicationLogToDisk;
    }

    public void ResetFoldersDefaults()
        => TelemetryStorageDirectory = new TelemetrySettings().StorageDirectory;
}
