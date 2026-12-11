using System.Xml.Linq;
using Xunit;

namespace Deckle.Audio.Tests;

// With EnableMsixTooling a library's Content lands under a folder named after it, where the P/Invoke loader never looks.
[Trait("Category", "regression")]
public sealed class PortAudioDeploymentTests
{
    [Fact]
    public void ThePortAudioLibraryIsDeclaredSoItLandsBesideTheApp()
    {
        XDocument project = XDocument.Load(Path.Combine(RepoRoot(), "src", "Deckle.Audio", "Deckle.Audio.csproj"));

        XElement? item = project.Descendants()
            .FirstOrDefault(e => (string?)e.Attribute("Include") == @"Native\win-x64\portaudio.dll");

        Assert.NotNull(item);
        Assert.Equal("None", item!.Name.LocalName);
        Assert.Equal("portaudio.dll", (string?)item.Attribute("Link"));
        Assert.NotNull(item.Attribute("CopyToOutputDirectory"));
        Assert.NotNull(item.Attribute("CopyToPublishDirectory"));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
