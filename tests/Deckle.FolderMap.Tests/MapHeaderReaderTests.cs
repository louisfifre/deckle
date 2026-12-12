using Xunit;

namespace Deckle.FolderMap.Tests;

// The header of each kind of file the map lists, read without a model.
[Trait("Category", "unit")]
public sealed class MapHeaderReaderTests
{
    [Fact]
    public void MarkdownFrontMatterGivesNameDescriptionAndVersion()
    {
        MapHeader? header = MapHeaderReader.Read("---\nname: publier\ndescription: Publie une release.\nversion: 1.2\n---\n# Other\nBody.\n", ".md");

        Assert.Equal(new MapHeader("publier", "Publie une release.", "1.2"), header);
    }

    [Fact]
    public void MarkdownWithoutFrontMatterGivesTheFirstHeadingAndParagraph()
    {
        MapHeader? header = MapHeaderReader.Read("# Carnet\n\n[![build](x.svg)](y)\n\nA notebook for\nfield notes.\n\nSecond paragraph.\n", ".md");

        Assert.Equal(new MapHeader("Carnet", "A notebook for field notes.", null), header);
    }

    [Fact]
    public void AHeadingInsideACodeFenceIsNotTheName()
    {
        MapHeader? header = MapHeaderReader.Read("```\n# not this\n```\n# Real\nText.\n", ".md");

        Assert.Equal("Real", header?.Name);
    }

    [Fact]
    public void MarkdownDescriptionIsCutAtAWordWithAnEllipsis()
    {
        string words = string.Join(' ', Enumerable.Repeat("lorem", 100));
        MapHeader? header = MapHeaderReader.Read("# T\n" + words + "\n", ".md");

        string description = header!.Description!;
        Assert.EndsWith("lorem…", description);
        Assert.InRange(description.Length, 290, 301);
    }

    [Theory]
    [InlineData("Thanks.\n")]
    [InlineData("")]
    [InlineData("Text before any heading.\n## Only a second level\n")]
    public void MarkdownWithNoHeaderHasNone(string text) => Assert.Null(MapHeaderReader.Read(text, ".md"));

    [Fact]
    public void PowerShellGivesTheSynopsis() =>
        Assert.Equal("Builds it.", MapHeaderReader.Read("<#\n.SYNOPSIS\nBuilds it.\n.DESCRIPTION\nLong.\n#>\nparam()\n", ".ps1")?.Description);

    [Fact]
    public void PowerShellFallsBackToTheDescription() =>
        Assert.Equal("Long text here.", MapHeaderReader.Read("<#\n.DESCRIPTION\nLong text\nhere.\n#>\n", ".ps1")?.Description);

    [Fact]
    public void PowerShellWithoutHelpHasNoHeader()
    {
        Assert.Null(MapHeaderReader.Read("# just a comment\nWrite-Host 1\n", ".ps1"));
        Assert.Null(MapHeaderReader.Read("<#\nnothing keyed\n#>\n", ".ps1"));
    }

    [Theory]
    [InlineData(".sh", "#!/bin/sh\n# Cleans up\n# the cache.\n\necho 1\n")]
    [InlineData(".py", "#!/usr/bin/env python\n# Cleans up\n# the cache.\nimport os\n")]
    [InlineData(".js", "#!/usr/bin/env node\n// Cleans up\n// the cache.\nconsole.log(1)\n")]
    [InlineData(".ts", "// Cleans up\n// the cache.\nlet a = 1\n")]
    [InlineData(".cmd", ":: Cleans up\nREM the cache.\n@echo off\n")]
    [InlineData(".bat", "REM Cleans up\n:: the cache.\n")]
    public void OtherScriptsGiveTheirLeadingComments(string extension, string text) =>
        Assert.Equal("Cleans up the cache.", MapHeaderReader.Read(text, extension)?.Description);

    [Theory]
    [InlineData(".sh", "#!/bin/sh\necho 1\n# later\n")]
    [InlineData(".py", "import os\n")]
    [InlineData(".cmd", "@echo off\n")]
    public void AScriptWithNoLeadingCommentHasNoHeader(string extension, string text) =>
        Assert.Null(MapHeaderReader.Read(text, extension));

    [Fact]
    public void AKindWithNoHeaderConventionHasNone() => Assert.Null(MapHeaderReader.Read("# x\ny\n", ".json"));

    [Fact]
    public void TheInventoryCarriesTheHeaderOfEachFile()
    {
        using var scratch = new ScratchFolder();
        scratch.File("# Guide\nHow to work here.\n", "AGENTS.md");
        scratch.File("Thanks.\n", "CONTRIBUTING.md");
        scratch.File("<#\n.SYNOPSIS\nBuilds.\n#>\n", "scripts", "build.ps1");

        MapInventory map = MapInventory.Build(scratch.Path, TestContext.Current.CancellationToken);

        Assert.Equal("Guide", map.Items.Single(i => i.Id == "AGENTS.md").Header?.Name);
        Assert.Equal("Builds.", map.Items.Single(i => i.Id == "scripts/build.ps1").Header?.Description);
        Assert.Null(map.Items.Single(i => i.Id == "CONTRIBUTING.md").Header);
    }
}
