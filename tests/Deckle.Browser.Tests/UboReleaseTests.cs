using System.Net;
using Xunit;

namespace Deckle.Browser.Tests;

// The two readers of uBlock Origin's release data.
[Trait("Category", "unit")]
public sealed class UboReleaseParsingTests
{
    [Theory]
    [InlineData("""{"tag_name":"1.78.0"}""", "1.78.0")]
    [InlineData("""{"tag_name":"1.78"}""", "1.78")]
    [InlineData("""{"tag_name":"../x"}""", null)]
    [InlineData("""{"tag_name":"1.2.3-beta"}""", null)]
    [InlineData("""{"tag_name":"v1.2.3"}""", null)]
    [InlineData("""{"tag_name":12}""", null)]
    [InlineData("""{"name":"1.2.3"}""", null)]
    [InlineData("not json", null)]
    public void OnlyDottedNumbersAreATag(string json, string? expected) =>
        Assert.Equal(expected, UboRelease.ParseLatestTag(json));

    [Theory]
    [InlineData("1.78.0", "1.77.4", true)]
    [InlineData("1.100.0", "1.99.9", true)]
    [InlineData("1.77.4", "1.77.4", false)]
    [InlineData("1.77.3", "1.77.4", false)]
    [InlineData("1.78", "1.77.9", true)]
    public void TagsAreComparedAsVersions(string candidate, string kept, bool newer) =>
        Assert.Equal(newer, UboRelease.IsNewer(candidate, kept));

    [Fact]
    public void RelativeImportsAreFoundAndNormalized()
    {
        const string text = """
            import { a } from './base.js';
            import './side.js';
            import {
                b,
                c,
            } from '../arglist-parser.js';
            export { d } from "./deep/more.js";
            import x from 'bare-package';
            import y from '../../../outside.js';
            const z = 'from ./not-an-import.js';
            """;
        Assert.Equal(
            ["js/arglist-parser.js", "js/resources/base.js", "js/resources/deep/more.js", "js/resources/side.js"],
            UboRelease.RelativeImports(text, "js/resources/scriptlets.js").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AnImportThatLeavesSrcIsDropped() =>
        Assert.Empty(UboRelease.RelativeImports("import a from '../../x.js';", "js/a.js"));
}

// The refresh over a Filters folder, with a fake server.
[Trait("Category", "integration")]
public sealed class UboReleaseRefreshTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-ubo-" + Guid.NewGuid().ToString("N"));

    public UboReleaseRefreshTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private string Modules => Path.Combine(_folder, FilterLists.UboFolderName);
    private string Marker => Path.Combine(_folder, UboRelease.CheckedFileName);

    private sealed class Server(string? latestJson) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        public HashSet<string> Missing { get; } = [];
        public string? UserAgent { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.ToString();
            Requests.Add(url);
            if (url == FilterLists.UboLatestRelease.ToString())
            {
                UserAgent = request.Headers.UserAgent.ToString();
                return Reply(latestJson is null ? HttpStatusCode.InternalServerError : HttpStatusCode.OK, latestJson ?? "");
            }
            if (Missing.Any(url.EndsWith)) return Reply(HttpStatusCode.NotFound, "");
            return url.Split("/src/")[1] switch
            {
                "js/resources/scriptlets.js" => Reply(HttpStatusCode.OK, "import { a } from './base.js';\n"),
                "js/resources/base.js" => Reply(HttpStatusCode.OK, "import p from '../arglist-parser.js';\n"),
                "js/arglist-parser.js" => Reply(HttpStatusCode.OK, "export const p = 1;\n"),
                _ => Reply(HttpStatusCode.NotFound, ""),
            };
        }

        private static Task<HttpResponseMessage> Reply(HttpStatusCode code, string body) =>
            Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) });
    }

    private void Keep(string tag, DateTimeOffset checkedAt)
    {
        Directory.CreateDirectory(Modules);
        File.WriteAllText(Path.Combine(Modules, UboRelease.TagFileName), tag);
        File.WriteAllText(Path.Combine(_folder, FilterLists.UboConvertedFileName(tag)), "[{\"old\":1}]");
        File.WriteAllText(Marker, "");
        File.SetLastWriteTimeUtc(Marker, checkedAt.UtcDateTime);
    }

    private static string Release(string tag) => $$"""{"tag_name":"{{tag}}"}""";

    [Fact]
    public async Task AFreshMarkerMakesNoRequestAtAll()
    {
        Keep("1.77.4", Now.AddDays(-1));
        var server = new Server(Release("1.80.0"));
        using var http = new HttpClient(server);

        UboRefreshOutcome outcome = await UboRelease.RefreshAsync(http, _folder, Now, _ => Task.FromResult<string?>("[1,2]"), TestContext.Current.CancellationToken);

        Assert.Equal(new UboRefreshOutcome(UboRefreshKind.Current, "1.77.4"), outcome);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task AStaleMarkerAndTheSameTagFetchesNoModule()
    {
        Keep("1.77.4", Now.AddDays(-5));
        var server = new Server(Release("1.77.4"));
        using var http = new HttpClient(server);

        UboRefreshOutcome outcome = await UboRelease.RefreshAsync(http, _folder, Now, _ => Task.FromResult<string?>("[1,2]"), TestContext.Current.CancellationToken);

        Assert.Equal(new UboRefreshOutcome(UboRefreshKind.Current, "1.77.4"), outcome);
        Assert.Equal([FilterLists.UboLatestRelease.ToString()], server.Requests);
        Assert.Equal("DeckleBrowser", server.UserAgent);
        Assert.False(FilterLists.IsStale(File.GetLastWriteTimeUtc(Marker), Now));
    }

    [Fact]
    public async Task ANewerTagIsFetchedByFollowingImportsConvertedAndKept()
    {
        Keep("1.77.4", Now.AddDays(-5));
        var server = new Server(Release("1.78.0"));
        using var http = new HttpClient(server);
        string? converted = null;

        UboRefreshOutcome outcome = await UboRelease.RefreshAsync(http, _folder, Now, async dir =>
        {
            converted = dir;
            Assert.True(File.Exists(Path.Combine(dir, "js", "arglist-parser.js")));
            Assert.True(File.Exists(Path.Combine(dir, "js", "resources", "base.js")));
            return await Task.FromResult<string?>("[{\"new\":1}]");
        }, TestContext.Current.CancellationToken);

        Assert.Equal(new UboRefreshOutcome(UboRefreshKind.Refreshed, "1.78.0"), outcome);
        Assert.NotNull(converted);
        Assert.Contains(server.Requests, r => r.Contains("/1.78.0/src/js/arglist-parser.js"));
        Assert.Equal("[{\"new\":1}]", File.ReadAllText(Path.Combine(_folder, "ubo-resources-1.78.0.json")));
        Assert.False(File.Exists(Path.Combine(_folder, "ubo-resources-1.77.4.json")));
        Assert.Equal("1.78.0", File.ReadAllText(Path.Combine(Modules, UboRelease.TagFileName)));
        Assert.True(File.Exists(Path.Combine(Modules, "js", "arglist-parser.js")));
        Assert.False(Directory.Exists(Modules + ".new"));
        Assert.False(FilterLists.IsStale(File.GetLastWriteTimeUtc(Marker), Now));
    }

    [Fact]
    public async Task NothingKeptFetchesThePinnedTagWithoutAsking()
    {
        var server = new Server(Release("9.9.9"));
        using var http = new HttpClient(server);

        UboRefreshOutcome outcome = await UboRelease.RefreshAsync(http, _folder, Now, _ => Task.FromResult<string?>("[1,2]"), TestContext.Current.CancellationToken);

        Assert.Equal(new UboRefreshOutcome(UboRefreshKind.First, FilterLists.UboTag), outcome);
        Assert.DoesNotContain(server.Requests, r => r == FilterLists.UboLatestRelease.ToString());
        Assert.True(File.Exists(Path.Combine(_folder, FilterLists.UboConvertedFileName())));
        Assert.Equal(FilterLists.UboTag, File.ReadAllText(Path.Combine(Modules, UboRelease.TagFileName)));
    }

    [Fact]
    public async Task AModuleThatFailsToFetchKeepsTheOldConversion()
    {
        Keep("1.77.4", Now.AddDays(-5));
        var server = new Server(Release("1.78.0"));
        server.Missing.Add("js/arglist-parser.js");
        using var http = new HttpClient(server);
        var failures = new List<string>();

        UboRefreshOutcome outcome = await UboRelease.RefreshAsync(
            http, _folder, Now, _ => Task.FromResult<string?>("[1,2]"), TestContext.Current.CancellationToken, failures.Add);

        Assert.Equal(new UboRefreshOutcome(UboRefreshKind.Failed, "1.77.4"), outcome);
        AssertOldKept();
        Assert.Single(failures);
    }

    [Fact]
    public async Task AConverterThatReturnsNullKeepsTheOldConversion()
    {
        Keep("1.77.4", Now.AddDays(-5));
        using var http = new HttpClient(new Server(Release("1.78.0")));

        UboRefreshOutcome outcome = await UboRelease.RefreshAsync(http, _folder, Now, _ => Task.FromResult<string?>(null), TestContext.Current.CancellationToken);

        Assert.Equal(new UboRefreshOutcome(UboRefreshKind.Failed, "1.77.4"), outcome);
        AssertOldKept();
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("1.2.3-beta")]
    public async Task ATagThatIsNotDottedNumbersIsRefused(string tag)
    {
        Keep("1.77.4", Now.AddDays(-5));
        var server = new Server(Release(tag));
        using var http = new HttpClient(server);

        UboRefreshOutcome outcome = await UboRelease.RefreshAsync(http, _folder, Now, _ => Task.FromResult<string?>("[1,2]"), TestContext.Current.CancellationToken);

        Assert.Equal(new UboRefreshOutcome(UboRefreshKind.Failed, "1.77.4"), outcome);
        Assert.Single(server.Requests);
        AssertOldKept();
    }

    private void AssertOldKept()
    {
        Assert.Equal("[{\"old\":1}]", File.ReadAllText(Path.Combine(_folder, "ubo-resources-1.77.4.json")));
        Assert.Equal("1.77.4", File.ReadAllText(Path.Combine(Modules, UboRelease.TagFileName)));
        Assert.False(Directory.Exists(Modules + ".new"));
        Assert.Empty(Directory.EnumerateFiles(_folder, "ubo-resources-1.78.0*"));
    }
}
