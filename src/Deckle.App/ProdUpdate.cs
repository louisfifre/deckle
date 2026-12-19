using System.Diagnostics;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Hosting;

namespace Deckle.App;

internal static class ProdUpdate
{
    internal const string CurrentFolderName = StagedUpdate.CurrentFolderName;
    internal const string NextFolderName = StagedUpdate.NextFolderName;
    internal const string ApplyScriptName = StagedUpdate.ApplyScriptName;

    internal const string NoUpdateVariable = StagedUpdate.NoUpdateVariable;

    private const string NoteFileName = "prod.txt";

    internal static bool TryHandOff(string[] args)
    {
        bool skip = Environment.GetEnvironmentVariable(NoUpdateVariable) is not null;
        Environment.SetEnvironmentVariable(NoUpdateVariable, null);
        if (skip) return false;

        if (Environment.GetEnvironmentVariable(CrashRelaunchPolicy.SupervisedVariable) is not null) return false;
        if (App.IsTransactionalMode(args) || App.IsSelfCheckMode(args)) return false;

        if (FindPendingRoot(AppContext.BaseDirectory) is not { } root) return false;

        try
        {
            using Process helper = StagedUpdate.StartHelper(root, "Deckle.exe", args);
            Note($"update handed off | helper_pid={helper.Id} | root={root}");
            return true;
        }
        catch (Exception ex)
        {
            Note($"update hand-off failed | ex_type={ExceptionTypeName.Of(ex)} | ex_message={ex.Message} | outcome=runs_current");
            return false;
        }
    }

    internal static string? FindPendingRoot(string baseDirectory)
        => StagedUpdate.FindPendingRoot(baseDirectory, "Deckle.exe");

    private static void Note(string line)
        => NoteFile.Append(
            Path.Combine(AppPaths.DiagnosticsDirectory, NoteFileName),
            $"pid={Environment.ProcessId} | {line}",
            DateTimeOffset.Now);
}
