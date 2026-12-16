using System.Globalization;

namespace Deckle.Folders.Cli;

internal static class SizesCommands
{
    private const int DefaultTop = 6;

    public static object Run(CommandContext context)
    {
        string folder = ItemPaths.ExistingFolder(context.Input("folder"));
        int top = DefaultTop;
        if (context.Optional("top") is { } word
            && (!int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out top) || top < 0))
        {
            throw new CommandFailure("Error.NotMeasured", "Reason.TopNotANumber", word);
        }

        SizeScan scan = SizeScan.Start(folder, new SizeScanOptions { HeaviestCount = top }, context.Cancel);
        SizeReport report = scan.Completion.GetAwaiter().GetResult();
        if (report.State == SizeScanState.Failed)
        {
            throw new CommandFailure("Error.NotMeasured", "Reason.FolderNotListed", folder);
        }

        return new
        {
            folder = report.Place,
            state = report.State.ToString().ToLowerInvariant(),
            totalBytes = report.TotalBytes,
            looseFiles = new { count = report.LooseFileCount, bytes = report.LooseFilesBytes, share = Round(report.LooseFilesShare) },
            folders = report.Folders.Select(f => new
            {
                name = f.Name,
                path = f.Path,
                bytes = f.Bytes,
                share = Round(f.Share),
                unreadableFolders = f.UnreadableFolders,
            }).ToArray(),
            heaviest = report.Heaviest.Take(top).Select(h => new
            {
                name = h.Name,
                path = h.Path,
                folder = h.FolderRelativeTo(report.Place),
                bytes = h.Size,
            }).ToArray(),
            unreadableFolders = report.UnreadableFolders,
            linksSkipped = report.LinksSkipped,
            seconds = Math.Round(report.Elapsed.TotalSeconds, 2),
        };
    }

    private static double Round(double share) => Math.Round(share, 4);
}
