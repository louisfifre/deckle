using System.Net;
using Xunit;

namespace Deckle.Browser.Tests;

// D8.6, "a refresh that fails keeps the old list": a fetch that fails leaves the
// kept list as it was, leaves no temporary file, and names the source to the
// log's callback.
[Trait("Category", "unit")]
public sealed class FilterDownloadFailureTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-download-" + Guid.NewGuid().ToString("N"));
    private static readonly FilterLists.Source Source = new("EasyList", new Uri("https://lists.invalid/list.txt"), "list.txt");

    public FilterDownloadFailureTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private sealed class Failing(HttpStatusCode code) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent("") });
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task AFailedFetchKeepsTheOldListAndNamesTheSource(HttpStatusCode code)
    {
        string path = Path.Combine(_folder, Source.FileName);
        File.WriteAllText(path, "||kept.example^\n");
        using var http = new HttpClient(new Failing(code));
        var named = new List<string>();

        bool fetched = await FilterDownload.FetchAsync(http, Source, path, named.Add, TestContext.Current.CancellationToken);

        Assert.False(fetched);
        Assert.Equal("||kept.example^\n", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".tmp"));
        Assert.Equal(["EasyList"], named);
    }
}
