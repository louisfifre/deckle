using System.Diagnostics;
using System.Security.Cryptography;

namespace Deckle.Shell.Taskbar;

internal sealed class VersionedNativeCopy
{
    public const string DllName = "Deckle.Shell.Taskbar.Native.dll";

    private readonly string _root;

    public VersionedNativeCopy(string root)
    {
        _root = root;
    }

    public string Root => _root;

    public static string DefaultRoot() =>
        Path.Combine(Deckle.Core.AppPaths.GetModuleDirectory(TaskbarSettingsModule.ModuleId), "native");

    public static string FolderNameFor(string sourcePath) =>
        FolderNameFor(sourcePath, SHA256.HashData(File.ReadAllBytes(sourcePath)));

    private static string FolderNameFor(string sourcePath, byte[] hash)
    {
        string version = FileVersionInfo.GetVersionInfo(sourcePath).FileVersion ?? "0.0.0.0";
        return $"{version}-{Convert.ToHexString(hash, 0, 4).ToLowerInvariant()}";
    }

    public string Ensure(string sourcePath)
    {
        byte[] sourceHash = SHA256.HashData(File.ReadAllBytes(sourcePath));
        string folder = Path.Combine(_root, FolderNameFor(sourcePath, sourceHash));
        string target = Path.Combine(folder, DllName);
        if (IsCopyOf(target, sourceHash)) return target;

        Directory.CreateDirectory(folder);
        string temporary = Path.Combine(folder, $"{DllName}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.Copy(sourcePath, temporary);
            try
            {
                File.Move(temporary, target, overwrite: true);
            }
            catch (IOException) when (IsCopyOf(target, sourceHash))
            {
            }
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return target;
    }

    private static bool IsCopyOf(string path, byte[] expectedHash)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return SHA256.HashData(stream).AsSpan().SequenceEqual(expectedHash);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void GrantPackagedAccess(string dllPath)
    {
        var info = new FileInfo(dllPath);
        System.Security.AccessControl.FileSecurity security = info.GetAccessControl();
        security.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
            new System.Security.Principal.SecurityIdentifier("S-1-15-2-1"),
            System.Security.AccessControl.FileSystemRights.ReadAndExecute,
            System.Security.AccessControl.AccessControlType.Allow));
        info.SetAccessControl(security);
    }

    public static void WriteInstance(string dllPath, string? instance)
    {
        string path = Path.Combine(Path.GetDirectoryName(dllPath)!, InstanceFileName);
        if (string.IsNullOrEmpty(instance))
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        if (instance.Length > 32 || !instance.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
            throw new ArgumentException("An instance name is 1 to 32 ASCII letters, digits or dashes.", nameof(instance));
        File.WriteAllText(path, instance);
    }

    public const string InstanceFileName = "Deckle.Shell.Taskbar.Native.instance";

    public IReadOnlyList<string> Sweep(string keepPath)
    {
        var removed = new List<string>();
        if (!Directory.Exists(_root)) return removed;

        string keepFolder = Path.GetFullPath(Path.GetDirectoryName(keepPath)!)
            .TrimEnd(Path.DirectorySeparatorChar);

        foreach (string folder in Directory.EnumerateDirectories(_root))
        {
            if (string.Equals(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar),
                              keepFolder, StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                Directory.Delete(folder, recursive: true);
                removed.Add(folder);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return removed;
    }
}

