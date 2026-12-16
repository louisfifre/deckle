using System;
using System.IO;

namespace Deckle.Core;

public static class AppPaths
{
    public const string AppFolderName = "Deckle";

    public const string SettingsMutexName = $"{AppFolderName}-Settings-Save";

    public const string DataRootEnvVar = "DECKLE_DATA_ROOT";

    public static string DefaultUserDataRoot          { get; }
    public static string SuiteDataRoot                { get; }
    public static string UserDataRoot                 { get; }
    public static string SettingsFilePath             { get; }
    public static string SecretsFilePath              { get; }
    public static string SettingsBackupDirectory      { get; }
    public static string RecoveryDirectory            { get; }
    public static string DictationRecoveryFilePath    { get; }
    public static string TakeAudioRecoveryFilePath    { get; }
    public static string TelemetryDirectory          { get; }
    public static string DiagnosticsDirectory         { get; }
    public static string CrashDumpsDirectory          { get; }
    public static string ModelsDirectory              { get; }
    public static string ModulesDirectory             { get; }

    public static string GetModuleDirectory(string moduleId)
    {
        if (string.IsNullOrWhiteSpace(moduleId))
            throw new ArgumentException("Module id must not be empty.", nameof(moduleId));
        if (!ModuleDirectoryName.IsSingleSegment(moduleId))
            throw new ArgumentException("Module id must be a single folder name.", nameof(moduleId));

        string dir = Path.Combine(ModulesDirectory, moduleId);
        Directory.CreateDirectory(dir);
        return dir;
    }

    static AppPaths()
    {
        DefaultUserDataRoot          = DefaultDataRoot.Resolve();
        SuiteDataRoot                = ResolveSuiteDataRoot();
        AppRoots roots               = AppRoots.For(AppIdentity.Current, SuiteDataRoot);
        UserDataRoot                 = roots.UserDataRoot;
        SettingsFilePath             = Path.Combine(UserDataRoot, "settings.json");
        SecretsFilePath              = Path.Combine(UserDataRoot, "secrets.dat");
        SettingsBackupDirectory      = Path.Combine(UserDataRoot, "backups");
        RecoveryDirectory            = Path.Combine(UserDataRoot, "recovery");
        DictationRecoveryFilePath    = Path.Combine(RecoveryDirectory, "dictation.dat");
        TakeAudioRecoveryFilePath    = Path.Combine(RecoveryDirectory, "take-audio.dat");
        TelemetryDirectory           = Path.Combine(UserDataRoot, "telemetry");
        DiagnosticsDirectory         = roots.DiagnosticsDirectory;
        CrashDumpsDirectory          = Path.Combine(DiagnosticsDirectory, "dumps");
        ModelsDirectory            = Path.Combine(UserDataRoot, "models");
        ModulesDirectory             = Path.Combine(UserDataRoot, "modules");

        Directory.CreateDirectory(UserDataRoot);
        Directory.CreateDirectory(TelemetryDirectory);
        Directory.CreateDirectory(DiagnosticsDirectory);
    }

    private static string ResolveSuiteDataRoot()
    {
        string? overrideRoot = Environment.GetEnvironmentVariable(DataRootEnvVar);
        if (!string.IsNullOrWhiteSpace(overrideRoot))
            return Path.GetFullPath(overrideRoot);

        return DefaultUserDataRoot;
    }
}
