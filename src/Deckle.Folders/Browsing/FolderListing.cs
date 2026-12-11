using System.Diagnostics;
using Deckle.Core;

namespace Deckle.Folders;

public sealed record FolderEntry(string Name, string Path, bool IsFolder, long? Size, DateTime Modified);

public enum FolderListingFailure
{
    None,
    NotFound,
    AccessDenied,
    Unreadable,
}

public sealed record FolderListingResult(IReadOnlyList<FolderEntry> Entries, FolderListingFailure Failure)
{
    public bool Succeeded => Failure == FolderListingFailure.None;

    public static FolderListingResult Failed(FolderListingFailure failure) => new([], failure);
}

public static class FolderListing
{
    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = false,
        RecurseSubdirectories = false,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    public static FolderListingResult List(string folder)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            var dir = new DirectoryInfo(folder);
            if (!dir.Exists) return Fail(FolderListingFailure.NotFound);

            var entries = new List<FolderEntry>();
            foreach (FileSystemInfo info in dir.EnumerateFileSystemInfos("*", Options))
            {
                entries.Add(info is FileInfo file
                    ? new FolderEntry(file.Name, file.FullName, false, file.Length, file.LastWriteTime)
                    : new FolderEntry(info.Name, info.FullName, true, null, info.LastWriteTime));
            }
            entries.Sort(Order);
            DeckleFoldersSource.Log.FolderListed(entries.Count, clock.ElapsedMilliseconds);
            return new FolderListingResult(entries, FolderListingFailure.None);
        }
        catch (DirectoryNotFoundException) { return Fail(FolderListingFailure.NotFound); }
        catch (UnauthorizedAccessException) { return Fail(FolderListingFailure.AccessDenied); }
        catch (IOException) { return Fail(FolderListingFailure.Unreadable); }
    }

    public static IReadOnlyList<FolderEntry> Subfolders(string folder)
    {
        FolderListingResult listing = List(folder);
        return [.. listing.Entries.Where(e => e.IsFolder)];
    }

    public static FolderListingResult ListFolders(string folder)
    {
        FolderListingResult listing = List(folder);
        return listing.Succeeded ? listing with { Entries = [.. listing.Entries.Where(e => e.IsFolder)] } : listing;
    }

    private static int Order(FolderEntry a, FolderEntry b)
    {
        if (a.IsFolder != b.IsFolder) return a.IsFolder ? -1 : 1;
        return FolderNameOrder.Comparer.Compare(a.Name, b.Name);
    }

    private static FolderListingResult Fail(FolderListingFailure failure)
    {
        DeckleFoldersSource.Log.FolderListingFailed(failure.ToString());
        return FolderListingResult.Failed(failure);
    }
}
