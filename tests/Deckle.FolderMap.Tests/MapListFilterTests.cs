using Xunit;

namespace Deckle.FolderMap.Tests;

// The boxes above the map's list, and the total of the rows they keep.
[Collection(FolderMapProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class MapListFilterTests
{
    private static MapInventory Sample(ScratchFolder scratch)
    {
        MapSampleRepository.Write(scratch);
        return MapInventory.Build(scratch.Path, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void AlwaysReadKeepsOnlyWhatEverySessionLoadsAndTheTotalMatchesTheRows()
    {
        using var scratch = new ScratchFolder();
        MapInventory map = Sample(scratch);
        var filter = MapListFilter.All with { AlwaysReadOnly = true };

        IReadOnlyList<MapItem> shown = filter.Apply(map.Items);

        Assert.NotEmpty(shown);
        Assert.All(shown, i => Assert.True(i.IsAlwaysRead));
        Assert.Equal(map.EstimatedAlwaysReadTokens, MapListFilter.EstimatedTokensOf(shown));
    }

    // The view's total reads the inventory's startup figure: the always-read
    // files in full plus the name and description of each skill and agent.
    [Fact]
    [Trait("Category", "regression")]
    public void TheStartupTotalIsTheAlwaysReadFilesPlusTheNameAndDescriptionOfSkillsAndAgents()
    {
        using var scratch = new ScratchFolder();
        MapInventory map = Sample(scratch);

        int alwaysRead = map.Items.Where(i => i.IsAlwaysRead).Sum(i => i.EstimatedTokens ?? 0);
        int described = map.Items.Where(i => !i.IsAlwaysRead).Sum(i => i.EstimatedStartupTokens ?? 0);

        Assert.All(map.Items.Where(i => i.IsAlwaysRead), i => Assert.Equal(i.EstimatedTokens, i.EstimatedStartupTokens));
        Assert.Equal(alwaysRead + described, map.EstimatedStartupTokens);
        var alwaysReadOnly = MapListFilter.All with { AlwaysReadOnly = true };
        Assert.True(map.EstimatedStartupTokens >= MapListFilter.EstimatedTokensOf(alwaysReadOnly.Apply(map.Items)));
    }

    [Fact]
    public void AHiddenKindLeavesTheList()
    {
        using var scratch = new ScratchFolder();
        MapInventory map = Sample(scratch);
        var filter = MapListFilter.All with { HiddenKinds = new HashSet<MapItemKind> { MapItemKind.Script } };

        IReadOnlyList<MapItem> shown = filter.Apply(map.Items);

        Assert.DoesNotContain(shown, i => i.Kind == MapItemKind.Script);
        Assert.Equal(map.Items.Count(i => i.Kind != MapItemKind.Script), shown.Count);
        Assert.Equal(map.Items.Count, MapListFilter.All.Apply(map.Items).Count);
    }

    [Fact]
    public void AHiddenFamilyLeavesTheList()
    {
        using var scratch = new ScratchFolder();
        MapInventory map = Sample(scratch);
        var filter = MapListFilter.All with { HiddenFamilies = new HashSet<MapFileFamily> { MapFileFamily.Code } };

        IReadOnlyList<MapItem> shown = filter.Apply(map.Items);

        Assert.DoesNotContain(shown, i => i.Family == MapFileFamily.Code);
        Assert.Equal(map.Items.Count(i => i.Family != MapFileFamily.Code), shown.Count);
        Assert.Contains(map.Items, i => i.Family == MapFileFamily.Code);
    }

    [Fact]
    public void TheFiltersCombine()
    {
        using var scratch = new ScratchFolder();
        MapInventory map = Sample(scratch);
        var filter = new MapListFilter(true, new HashSet<MapItemKind> { MapItemKind.Script })
        {
            HiddenFamilies = new HashSet<MapFileFamily> { MapFileFamily.Other },
        };

        IReadOnlyList<MapItem> shown = filter.Apply(map.Items);

        Assert.NotEmpty(shown);
        Assert.All(shown, i =>
        {
            Assert.True(i.IsAlwaysRead);
            Assert.NotEqual(MapItemKind.Script, i.Kind);
            Assert.NotEqual(MapFileFamily.Other, i.Family);
        });
        Assert.Equal(map.Items.Count(i => i.IsAlwaysRead && i.Kind != MapItemKind.Script && i.Family != MapFileFamily.Other), shown.Count);
    }

    [Fact]
    public void OnlyTheFamiliesTheFolderHoldsAreOffered()
    {
        using var scratch = new ScratchFolder();
        MapInventory map = Sample(scratch);

        IReadOnlyList<MapFileFamily> offered = MapFileFamilies.PresentIn(map.Items);

        Assert.Equal(map.Items.Select(i => i.Family).Distinct().Order(), offered.Order());
        Assert.DoesNotContain(MapFileFamily.Videos, offered);
        Assert.Contains(MapFileFamily.Documents, offered);
    }
}
