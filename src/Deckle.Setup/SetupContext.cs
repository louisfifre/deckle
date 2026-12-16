using System;
using System.Collections.Generic;

using Deckle.Core;

namespace Deckle.Setup;

public sealed class SetupContext
{
    public string Location { get; set; } = AppPaths.UserDataRoot;

    public bool InstallMode { get; init; }

    public string SourceDirectory { get; init; } = System.AppContext.BaseDirectory;

    public string? StubPath { get; init; }

    public string? CleanupDirectory { get; set; }

    public bool ResumesInstall { get; init; }

    public bool UpdateMode { get; init; }
    public UpdateService.AvailableUpdate? PendingUpdate { get; init; }

    public int? PredecessorProcessId { get; init; }

    public bool RelocateMode { get; init; }

    public string InstallDirectory { get; set; } = Deckle.Install.InstallPaths.DefaultInstallDir;
    public string DataDirectory { get; set; } = Deckle.Install.InstallPaths.DefaultDataDir;

    public IReadOnlySet<string> SelectedModules { get; set; } =
        new HashSet<string>(StringComparer.Ordinal);

    public string? RepairNotice { get; set; }

    public List<InstallResult> Results { get; } = new();

    public bool AllSucceeded
    {
        get
        {
            foreach (var r in Results) if (!r.Success) return false;
            return Results.Count > 0;
        }
    }
}

public sealed record InstallResult(
    string ItemId,
    string DisplayName,
    bool Success,
    string? ErrorMessage,
    long? Bytes);
