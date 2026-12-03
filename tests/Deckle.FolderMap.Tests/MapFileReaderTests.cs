using Xunit;

namespace Deckle.FolderMap.Tests;

// What Map reads of one file on its own, for the Details pane of every mode:
// the header within the first 64 KB, the files the file cites, and the
// inventory's answer for the files that cite it.
[Collection(FolderMapProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class MapFileReaderTests
{
    [Fact]
    public void AHeaderIsReadFromTheFileAsMapReadsIt()
    {
        using var scratch = new ScratchFolder();
        string path = scratch.File("---\nname: publier\ndescription: Publie une release.\nversion: 1.2\n---\nBody\n", "SKILL.md");

        Assert.Equal(new MapHeader("publier", "Publie une release.", "1.2"), MapFileReader.ReadHeader(path));
    }

    [Fact]
    public void AHeaderBeyondTheFirst64KilobytesIsNotRead()
    {
        using var scratch = new ScratchFolder();
        string path = scratch.File(new string('x', MapFileReader.HeaderBytes + 10) + "\n\n# Late heading\n", "notes.md");

        Assert.Null(MapFileReader.ReadHeader(path));
    }

    [Fact]
    public void AFileWithoutAHeaderOrAKindOfHeaderHasNone()
    {
        using var scratch = new ScratchFolder();

        Assert.Null(MapFileReader.ReadHeader(scratch.File("just words\n", "plain.md")));
        Assert.Null(MapFileReader.ReadHeader(scratch.File("# Title\n", "picture.png")));
        Assert.Null(MapFileReader.ReadHeader(System.IO.Path.Combine(scratch.Path, "missing.md")));
    }

    [Fact]
    public void AByteOrderMarkDoesNotHideTheFrontMatter()
    {
        using var scratch = new ScratchFolder();
        string path = System.IO.Path.Combine(scratch.Path, "bom.md");
        File.WriteAllText(path, "---\nname: avec-bom\n---\n", new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        Assert.Equal("avec-bom", MapFileReader.ReadHeader(path)?.Name);
    }

    [Fact]
    public void OnlyTheKindsMapListsHaveLinks()
    {
        using var scratch = new ScratchFolder();
        MapSampleRepository.Write(scratch);

        Assert.True(MapFileReader.ListsLinks(System.IO.Path.Combine(scratch.Path, "CLAUDE.md"), scratch.Path));
        Assert.True(MapFileReader.ListsLinks(System.IO.Path.Combine(scratch.Path, "scripts", "build.ps1"), scratch.Path));
        Assert.False(MapFileReader.ListsLinks(System.IO.Path.Combine(scratch.Path, "docs", "guide.md"), scratch.Path));
        Assert.False(MapFileReader.ListsLinks(System.IO.Path.Combine(scratch.Path, ".mcp.json"), scratch.Path));
    }

    [Fact]
    public void ACitedFileIsFoundFromTheCitingFileAlone()
    {
        using var scratch = new ScratchFolder();
        scratch.File("# Readme\n", "README.md");
        scratch.File("# Contributing\n", "CONTRIBUTING.md");
        scratch.File("param()\n", "scripts", "build.ps1");
        string agents = scratch.File(
            "# Agents\nSee [the readme](README.md#top), [again](README.md), [web](https://example.org/a.md), [none](missing.md).\n"
            + "Run `scripts/build.ps1`.\n@CONTRIBUTING.md\n", "AGENTS.md");

        IReadOnlyList<MapCitation> cites = MapFileReader.ReadCites(agents, scratch.Path);

        Assert.Equal(["build.ps1", "CONTRIBUTING.md", "README.md"], cites.Select(c => c.Name));
        Assert.Equal(["scripts/build.ps1", "CONTRIBUTING.md", "README.md"], cites.Select(c => c.RelativePath));
    }

    [Fact]
    public void AFileCitesItsSkillByTheSkillsFolder()
    {
        using var scratch = new ScratchFolder();
        scratch.File("---\nname: publier\ndescription: d\n---\n", ".claude", "skills", "publier", "SKILL.md");
        string claude = scratch.File("[publier](.claude/skills/publier)\n", "CLAUDE.md");

        MapCitation cited = Assert.Single(MapFileReader.ReadCites(claude, scratch.Path));

        Assert.Equal("publier", cited.Name);
        Assert.Equal(".claude/skills/publier/SKILL.md", cited.RelativePath);
    }

    [Fact]
    public void AFileThatCitesNothingOrIsNotListedCitesNothing()
    {
        using var scratch = new ScratchFolder();
        scratch.File("# Readme\n", "README.md");
        string guide = scratch.File("[readme](../README.md)\n", "docs", "guide.md");
        string readme = System.IO.Path.Combine(scratch.Path, "README.md");

        Assert.Empty(MapFileReader.ReadCites(guide, scratch.Path));
        Assert.Empty(MapFileReader.ReadCites(readme, scratch.Path));
    }

    [Fact]
    public void WhatAFileCitesAgreesWithTheInventory()
    {
        using var scratch = new ScratchFolder();
        MapSampleRepository.Write(scratch);
        MapInventory map = MapInventory.Build(scratch.Path, TestContext.Current.CancellationToken);

        foreach (MapItem item in map.Items.Where(i => i.Kind != MapItemKind.McpServer))
        {
            var alone = MapFileReader.ReadCites(item.Path, scratch.Path).Select(c => c.RelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var inventory = map.LinksFrom(item).Select(l => l.ToId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Assert.True(alone.IsSubsetOf(inventory), $"{item.Id}: {string.Join(", ", alone.Except(inventory))} not in the inventory's links");
        }
    }

    [Fact]
    public void TheInventoryFindsAFileByItsFullPathAndNeverAServer()
    {
        using var scratch = new ScratchFolder();
        MapSampleRepository.Write(scratch);
        MapInventory map = MapInventory.Build(scratch.Path, TestContext.Current.CancellationToken);

        Assert.Equal("CLAUDE.md", map.FindFile(System.IO.Path.Combine(scratch.Path, "CLAUDE.md"))?.Id);
        Assert.Null(map.FindFile(System.IO.Path.Combine(scratch.Path, ".mcp.json")));
        Assert.Null(map.FindFile(System.IO.Path.Combine(scratch.Path, "docs", "guide.md")));
        Assert.Null(map.FindFile(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "elsewhere.md")));
    }
}
