namespace Deckle.Diagnostics;

// CoreCLR reads DOTNET_DbgEnableMiniDump once at startup; set from Main it is ignored and runtimeconfig.json has no equivalent.
public static class CrashDumpCapture
{
    public const string EnableVariable = "DOTNET_DbgEnableMiniDump";
    public const string TypeVariable   = "DOTNET_DbgMiniDumpType";
    public const string NameVariable   = "DOTNET_DbgMiniDumpName";

    public enum DumpType { Mini = 1, Heap = 2, Triage = 3, Full = 4 }

    public const DumpType DefaultType = DumpType.Mini;

    public const int RetainedDumps = 3;

    public const string FileExtension = ".dmp";

    public const string FileNameTemplate = "Deckle-crash-%t-%p" + FileExtension;

    public enum Decision
    {
        AlreadyArmed,
        ArmAndRelaunch,
        LeftOff,
    }

    public static Decision Decide(string? enableVariableValue)
    {
        if (string.IsNullOrWhiteSpace(enableVariableValue)) return Decision.ArmAndRelaunch;
        return enableVariableValue.Trim() == "1" ? Decision.AlreadyArmed : Decision.LeftOff;
    }

    public static IReadOnlyDictionary<string, string> Variables(string dumpDirectory, DumpType type = DefaultType)
        => new Dictionary<string, string>
        {
            [EnableVariable] = "1",
            [TypeVariable]   = ((int)type).ToString(),
            [NameVariable]   = Path.Combine(dumpDirectory, FileNameTemplate),
        };

    public static IReadOnlyList<FileInfo> Prune(string dumpDirectory, int keep = RetainedDumps)
    {
        if (!Directory.Exists(dumpDirectory)) return Array.Empty<FileInfo>();

        var dumps = new DirectoryInfo(dumpDirectory)
            .EnumerateFiles("*" + FileExtension)
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .ToList();

        var kept = new List<FileInfo>(keep);
        foreach (var dump in dumps)
        {
            if (kept.Count < keep) { kept.Add(dump); continue; }
            try { dump.Delete(); } catch { kept.Add(dump); }
        }
        return kept;
    }
}
