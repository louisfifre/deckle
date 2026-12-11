using System.Collections.Generic;
using Deckle.Catalog;
using Deckle.Core;
using Deckle.Diagnostics.Telemetry;

namespace Deckle.Diagnostics.Logging.Views;

public partial class DiagnosticsViewModel
{
    public IReadOnlyList<SettingDescriptor> LogsSettings =>
    [
        Setting.Group("LoggingDetailedCard",
            () => DetailedLogs,
            value => DetailedLogs = value,
            defaultValue: () => new LoggingSettings().DetailedLogs,
            children:
            [
                Setting.Toggle("LoggingAmbientCard",
                    () => AmbientDetails, value => AmbientDetails = value,
                    defaultValue: () => new LoggingSettings().AmbientDetails),
                Setting.Toggle("LoggingTranscriptionCard",
                    () => TranscriptionDetails, value => TranscriptionDetails = value,
                    defaultValue: () => new LoggingSettings().TranscriptionDetails),
                Setting.Toggle("LoggingLlmCard",
                    () => LlmDetails, value => LlmDetails = value,
                    defaultValue: () => new LoggingSettings().LlmDetails),
                Setting.Toggle("LoggingAutocorrectCard",
                    () => AutocorrectDetails, value => AutocorrectDetails = value,
                    defaultValue: () => new LoggingSettings().AutocorrectDetails),
                Setting.Toggle("LoggingInputCard",
                    () => InputDetails, value => InputDetails = value,
                    defaultValue: () => new LoggingSettings().InputDetails),
                Setting.Toggle("LoggingWindowingCard",
                    () => WindowingDetails, value => WindowingDetails = value,
                    defaultValue: () => new LoggingSettings().WindowingDetails),
            ]),

        Setting.Toggle("GeneralAppLogCard",
            () => ApplicationLogToDisk,
            value => ApplicationLogToDisk = value,
            defaultValue: () => new LoggingSettings().ApplicationLogToDisk,
            confirmOnEnable: TelemetryConsent.RequestApplicationLog),
    ];

    public IReadOnlyList<SettingDescriptor> FoldersSettings =>
    [
        Setting.Path("GeneralStorageFolderCard",
            () => TelemetryStorageDirectory,
            value => TelemetryStorageDirectory = value,
            new PathArgs(
                FolderPickerMode.Configure,
                DefaultPath: () => AppPaths.TelemetryDirectory),
            defaultValue: () => new TelemetrySettings().StorageDirectory),
        Setting.Path("DiagnosticsFilesCard",
            () => AppPaths.DiagnosticsDirectory,
            _ => { },
            new PathArgs(
                FolderPickerMode.OpenOnly,
                DefaultPath: () => AppPaths.DiagnosticsDirectory)),
    ];
}
