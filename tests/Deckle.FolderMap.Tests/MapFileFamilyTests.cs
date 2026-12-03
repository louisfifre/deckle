using Xunit;

namespace Deckle.FolderMap.Tests;

// The table that puts a file in a family by its extension (spec, "Picturing
// what a folder holds" 5).
public sealed class MapFileFamilyTests
{
    [Theory]
    [InlineData("notes.md", MapFileFamily.Documents)]
    [InlineData("report.PDF", MapFileFamily.Documents)]
    [InlineData("build.ps1", MapFileFamily.Code)]
    [InlineData("App.csproj", MapFileFamily.Code)]
    [InlineData(".mcp.json", MapFileFamily.Code)]
    [InlineData("index.html", MapFileFamily.Web)]
    [InlineData("site.css", MapFileFamily.Web)]
    [InlineData("photo.heic", MapFileFamily.Images)]
    [InlineData("logo.svg", MapFileFamily.Images)]
    [InlineData("song.flac", MapFileFamily.Sounds)]
    [InlineData("clip.mkv", MapFileFamily.Videos)]
    [InlineData("LICENSE", MapFileFamily.Other)]
    [InlineData("archive.zip", MapFileFamily.Other)]
    [InlineData("trailing.", MapFileFamily.Other)]
    public void AnExtensionPutsAFileInItsFamily(string name, MapFileFamily expected) =>
        Assert.Equal(expected, MapFileFamilies.Of(name));

    [Theory]
    [InlineData("a.html", "a.htm")]
    [InlineData("a.jpg", "a.jpeg")]
    [InlineData("a.tif", "a.tiff")]
    [InlineData("a.yaml", "a.yml")]
    public void TheFormatsOfOneFamilyShareIt(string first, string second) =>
        Assert.Equal(MapFileFamilies.Of(first), MapFileFamilies.Of(second));

    [Fact]
    public void ThePathOfAFileGivesItsFamilyAsItsNameDoes() =>
        Assert.Equal(MapFileFamily.Images, MapFileFamilies.Of(@"C:\Code\my.folder\pics\a.PNG"));
}
