using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deckle.Install;

public static class ReleaseResolver
{
    private const string Repo = "louisfifre/deckle";

    internal const int PageSize = 100;

    internal const int MaxPages = 10;

    private static readonly HttpClient s_http = CreateClient();

    public sealed record ResolvedRelease(string Tag, string ZipUrl, string Sha256Url, long ZipSize);

    public static Task<ResolvedRelease> ResolveLatestAsync(CancellationToken ct) =>
        ResolveLatestAsync(FetchPageAsync, ct);

    internal static async Task<ResolvedRelease> ResolveLatestAsync(
        Func<int, CancellationToken, Task<GitHubRelease[]>> fetchPage, CancellationToken ct)
    {
        for (int page = 1; page <= MaxPages; page++)
        {
            GitHubRelease[] releases = await fetchPage(page, ct).ConfigureAwait(false);
            if (releases.Any(IsPublishedAppRelease))
                return ResolveLatestAppRelease(releases);
            if (releases.Length < PageSize)
                break;
        }

        throw new InvalidOperationException("No published Deckle app release found on GitHub.");
    }

    private static async Task<GitHubRelease[]> FetchPageAsync(int page, CancellationToken ct)
    {
        string api = $"https://api.github.com/repos/{Repo}/releases?per_page={PageSize}&page={page}";

        await using Stream stream = await s_http.GetStreamAsync(api, ct).ConfigureAwait(false);
        GitHubRelease[]? releases = await JsonSerializer
            .DeserializeAsync(stream, ReleaseJsonContext.Default.GitHubReleaseArray, ct)
            .ConfigureAwait(false);

        return releases ?? [];
    }

    public static async Task<string> GetSha256Async(ResolvedRelease release, CancellationToken ct)
    {
        string content = await s_http.GetStringAsync(release.Sha256Url, ct).ConfigureAwait(false);
        string hex = content.Trim().Split(' ', '\t', '\n', '\r')[0].ToLowerInvariant();

        if (hex.Length != 64 || !hex.All(Uri.IsHexDigit))
            throw new InvalidOperationException(
                $"Release {release.Tag} has a malformed SHA-256 sidecar ({hex.Length} characters).");
        return hex;
    }

    public static string BareVersion(string tag) => tag.StartsWith('v') ? tag[1..] : tag;

    internal static ResolvedRelease ResolveLatestAppRelease(IEnumerable<GitHubRelease> releases)
    {
        GitHubRelease? latest = releases
            .Where(IsPublishedAppRelease)
            .OrderByDescending(r => ParseAppVersion(r.TagName!))
            .FirstOrDefault();

        if (latest?.TagName is not { } tag)
            throw new InvalidOperationException("No published Deckle app release found on GitHub.");

        string zipName = $"Deckle-{tag}.zip";
        string shaName = $"{zipName}.sha256";
        GitHubAsset zipAsset = FindRequiredAsset(latest, zipName);
        GitHubAsset shaAsset = FindRequiredAsset(latest, shaName);

        return new ResolvedRelease(
            tag,
            RequireAssetUrl(zipAsset, zipName),
            RequireAssetUrl(shaAsset, shaName),
            zipAsset.Size);
    }

    private static bool IsPublishedAppRelease(GitHubRelease release) =>
        !release.Draft && !release.Prerelease && TryParseAppVersion(release.TagName, out _);

    private static bool TryParseAppVersion(string? tag, out Version version)
    {
        version = new Version();
        if (tag is null || tag.Length < 2 || tag[0] != 'v') return false;
        string bare = tag[1..];
        if (!Version.TryParse(bare, out Version? parsed) || parsed is null) return false;
        if (parsed.Major < 0 || parsed.Minor < 0 || parsed.Build < 0 || parsed.Revision >= 0)
            return false;

        if (!string.Equals(bare, parsed.ToString(3), StringComparison.Ordinal)) return false;
        version = parsed;
        return true;
    }

    private static Version ParseAppVersion(string tag)
    {
        _ = TryParseAppVersion(tag, out Version version);
        return version;
    }

    private static GitHubAsset FindRequiredAsset(GitHubRelease release, string expectedName)
    {
        GitHubAsset[] matches = (release.Assets ?? [])
            .Where(a => string.Equals(a.Name, expectedName, StringComparison.Ordinal))
            .Take(2)
            .ToArray();

        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new InvalidOperationException(
                $"Release {release.TagName} is missing required asset {expectedName}."),
            _ => throw new InvalidOperationException(
                $"Release {release.TagName} lists required asset {expectedName} more than once."),
        };
    }

    private static string RequireAssetUrl(GitHubAsset asset, string name) =>
        !string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl)
            ? asset.BrowserDownloadUrl
            : throw new InvalidOperationException($"Release asset {name} has no download URL.");

    private static HttpClient CreateClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Deckle-Installer");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}

internal sealed class GitHubRelease
{
    public string? TagName { get; set; }
    public bool Draft { get; set; }
    public bool Prerelease { get; set; }
    public GitHubAsset[]? Assets { get; set; }
}

internal sealed class GitHubAsset
{
    public string? Name { get; set; }
    public string? BrowserDownloadUrl { get; set; }
    public long Size { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(GitHubRelease[]))]
internal partial class ReleaseJsonContext : JsonSerializerContext;
