using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace Deckle.Folders;

public static partial class SizesSample
{
    private const long Mo = 1024 * 1024;

    private static readonly DateTime Base = new(2026, 11, 5, 10, 0, 0, DateTimeKind.Local);

    public static void AddTo(string sampleRoot)
    {
        string videos = Folder(sampleRoot, "Vidéos");
        Sparse(videos, "2026-06-14 Mariage.mp4", 1_434 * Mo);
        Sparse(videos, "Anniversaire Léa.mov", 618 * Mo);
        string raw = Folder(videos, "Rushes");
        Sparse(raw, "C0001.MP4", 2_150 * Mo);
        Sparse(raw, "C0002.MP4", 1_820 * Mo);
        Sparse(raw, "C0003.MP4", 96 * Mo);

        string projects = Path.Combine(sampleRoot, "Projets");
        Directory.CreateDirectory(projects);
        Sparse(projects, "Archive-clients.zip", 862 * Mo);
        string mockups = Folder(projects, "Maquettes");
        Sparse(mockups, "Site-folders.fig", 243 * Mo);
        Sparse(mockups, "Affiche-A2.psd", 418 * Mo);

        string music = Folder(sampleRoot, "Musique");
        Sparse(music, "Concert-2025.flac", 312 * Mo);
        Sparse(music, "Répétition.wav", 64 * Mo);

        Folder(projects, EmptyFolder);
    }

    public const string EmptyFolder = "Brouillons";
    public static string EmptyFolderPath(string sampleRoot) => Path.Combine(sampleRoot, "Projets", EmptyFolder);

    public static IDisposable AddUnreadableFolder(string sampleRoot, out string path)
    {
        string folder = Path.Combine(sampleRoot, "Projets", "Privé");
        Directory.CreateDirectory(folder);
        var info = new DirectoryInfo(folder);
        var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!,
            FileSystemRights.ListDirectory, AccessControlType.Deny);
        DirectorySecurity security = info.GetAccessControl();
        security.AddAccessRule(rule);
        info.SetAccessControl(security);
        path = folder;
        return new Undo(() =>
        {
            DirectorySecurity back = info.GetAccessControl();
            back.RemoveAccessRule(rule);
            info.SetAccessControl(back);
            Directory.Delete(folder);
        });
    }

    private sealed class Undo(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }

    private static string Folder(string parent, string name)
    {
        string path = Path.Combine(parent, name);
        Directory.CreateDirectory(path);
        return path;
    }

    private static void Sparse(string parent, string name, long bytes)
    {
        string path = Path.Combine(parent, name);
        using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
        {
            MarkSparse(stream.SafeFileHandle);
            stream.SetLength(bytes);
        }
        File.SetLastWriteTime(path, Base.AddDays(-(int)(bytes % 300)));
    }

    private static void MarkSparse(SafeFileHandle handle) =>
        _ = DeviceIoControl(handle, FsctlSetSparse, 0, 0, 0, 0, out _, 0);

    private const uint FsctlSetSparse = 0x000900C4;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(SafeFileHandle device, uint code,
        nint inBuffer, uint inSize, nint outBuffer, uint outSize, out uint returned, nint overlapped);
}
