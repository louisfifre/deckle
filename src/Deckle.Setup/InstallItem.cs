using System;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Core;

namespace Deckle.Setup;

internal sealed record InstallItem
{
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    public long SizeBytes { get; init; }

    public required Func<bool> IsInstalled { get; init; }

    public required Func<IProgress<Downloader.DownloadProgress>, CancellationToken, Task<ProvisioningResult>> RunAsync { get; init; }
}
