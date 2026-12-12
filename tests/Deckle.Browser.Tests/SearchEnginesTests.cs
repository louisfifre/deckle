using Xunit;

namespace Deckle.Browser.Tests;

// The engines the address field searches with: Google built in, the ones a
// person adds by a name and an address with %s, the default among them.
[Trait("Category", "unit")]
public sealed class SearchEnginesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-browser-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void GoogleIsBuiltInAndTheDefault()
    {
        var engines = new SearchEngines();

        SearchEngine google = Assert.Single(engines.All);
        Assert.Equal("Google", google.Name);
        Assert.True(google.IsBuiltIn);
        Assert.Equal(google, engines.Default);
        Assert.False(engines.DefaultDiffers);
    }

    [Fact]
    public void AnEngineIsAddedByItsNameAndItsAddress()
    {
        var engines = new SearchEngines();

        Assert.Equal(SearchEngineProblem.None, engines.Add("  Example ", " https://example.com/?q=%s "));

        Assert.Equal(["Google", "Example"], engines.All.Select(e => e.Name));
        Assert.Equal("https://example.com/?q=%s", engines.All[1].Address);
        Assert.False(engines.All[1].IsBuiltIn);
    }

    [Theory]
    [InlineData("", "https://example.com/?q=%s", SearchEngineProblem.NameMissing)]
    [InlineData("   ", "https://example.com/?q=%s", SearchEngineProblem.NameMissing)]
    [InlineData("google", "https://example.com/?q=%s", SearchEngineProblem.NameTaken)]
    [InlineData("Example", "https://example.com/?q=", SearchEngineProblem.AddressWithoutWords)]
    [InlineData("Example", "https://example.com/search", SearchEngineProblem.AddressWithoutWords)]
    [InlineData("Example", "http://example.com/?q=%s", SearchEngineProblem.AddressNotHttps)]
    [InlineData("Example", "example.com/?q=%s", SearchEngineProblem.AddressNotHttps)]
    [InlineData("Example", "ftp://example.com/?q=%s", SearchEngineProblem.AddressNotHttps)]
    [InlineData("Example", "https://?q=%s", SearchEngineProblem.AddressNotHttps)]
    [InlineData("Example", "", SearchEngineProblem.AddressNotHttps)]
    public void AnEngineThatIsNotValidIsRefusedAndAddsNothing(string name, string address, SearchEngineProblem problem)
    {
        var engines = new SearchEngines();

        Assert.Equal(problem, engines.Add(name, address));
        Assert.Equal(problem, engines.Check(name, address));
        Assert.Single(engines.All);
    }

    [Fact]
    public void ANameAlreadyAddedIsRefusedWhateverItsCase()
    {
        var engines = new SearchEngines();
        engines.Add("Example", "https://example.com/?q=%s");

        Assert.Equal(SearchEngineProblem.NameTaken, engines.Add("EXAMPLE", "https://other.example/?q=%s"));
    }

    [Fact]
    public void TheDefaultIsChosenAmongTheEngines()
    {
        var engines = new SearchEngines();
        engines.Add("Example", "https://example.com/?q=%s");

        Assert.True(engines.SetDefault("example"));
        Assert.Equal("Example", engines.Default.Name);
        Assert.True(engines.DefaultDiffers);
        Assert.False(engines.SetDefault("Nothing"));
        Assert.Equal("Example", engines.Default.Name);
    }

    [Fact]
    public void AnEngineAddedIsRemovedAndTheDefaultFallsBackToGoogle()
    {
        var engines = new SearchEngines();
        engines.Add("Example", "https://example.com/?q=%s");
        engines.SetDefault("Example");

        Assert.True(engines.Remove("Example"));

        Assert.Single(engines.All);
        Assert.Equal("Google", engines.Default.Name);
    }

    [Fact]
    public void GoogleCannotBeRemoved()
    {
        var engines = new SearchEngines();

        Assert.False(engines.Remove("Google"));
        Assert.Single(engines.All);
    }

    [Fact]
    public void ResettingTheDefaultKeepsTheEnginesAdded()
    {
        var engines = new SearchEngines();
        engines.Add("Example", "https://example.com/?q=%s");
        engines.SetDefault("Example");

        engines.ResetDefault();

        Assert.Equal("Google", engines.Default.Name);
        Assert.Equal(2, engines.All.Count);
    }

    [Theory]
    [InlineData("two words", "https://example.com/?q=two%20words")]
    [InlineData("a&b=c d", "https://example.com/?q=a%26b%3Dc%20d")]
    [InlineData("100% sûr", "https://example.com/?q=100%25%20s%C3%BBr")]
    [InlineData("%s", "https://example.com/?q=%25s")]
    public void TheAddressPutsTheWordsUrlEncodedWherePercentSStands(string words, string expected)
    {
        var engines = new SearchEngines();
        engines.Add("Example", "https://example.com/?q=%s");
        engines.SetDefault("Example");

        Assert.Equal(new Uri(expected), engines.AddressFor(words));
    }

    [Fact]
    public void TheAddressOfGoogleIsItsSearch()
    {
        Assert.Equal(new Uri("https://www.google.com/search?q=two%20words"), new SearchEngines().AddressFor("two words"));
    }

    [Fact]
    public void TheEnginesComeBackFromTheFile()
    {
        string path = Path.Combine(_folder, "search-engines.json");
        var engines = new SearchEngines();
        engines.Add("Example", "https://example.com/?q=%s");
        engines.Add("Other", "https://other.example/s/%s");
        engines.SetDefault("Other");
        SearchEnginesStore.Save(engines, path);

        SearchEngines loaded = SearchEnginesStore.Load(path);

        Assert.Equal(["Google", "Example", "Other"], loaded.All.Select(e => e.Name));
        Assert.Equal("Other", loaded.Default.Name);
    }

    [Fact]
    public void AMissingFileIsGoogleAlone()
    {
        SearchEngines loaded = SearchEnginesStore.Load(Path.Combine(_folder, "none.json"));

        Assert.Single(loaded.All);
        Assert.Equal("Google", loaded.Default.Name);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("{\"Engines\":[null,{\"Name\":null,\"Address\":\"https://x.example/%s\"},{\"Name\":\"Bad\",\"Address\":\"http://x.example/%s\"}],\"Default\":\"Gone\"}")]
    public void ADamagedFileIsGoogleAloneAndNeverThrows(string text)
    {
        string path = Path.Combine(_folder, "search-engines.json");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(path, text);

        SearchEngines loaded = SearchEnginesStore.Load(path);

        Assert.Single(loaded.All);
        Assert.Equal("Google", loaded.Default.Name);
    }
}
