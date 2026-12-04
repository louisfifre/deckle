using Xunit;

namespace Deckle.Folders.Tests;

// The properties the list and the large rows show, chosen per view and kept
// across restarts: the defaults, a property added at the end, one removed,
// Name that stays, the file read again, and a file that cannot be read.
[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class ViewPropertiesTests
{
    [Fact]
    public void TheListStartsWithNameAloneAndTheLargeRowsWithTypeAndSize()
    {
        using var scratch = new ScratchFolder();

        var store = new ViewProperties(scratch.Folder("data"));

        Assert.Equal([ViewPropertyId.Name], store.Of(PropertyView.List));
        Assert.Equal([ViewPropertyId.Type, ViewPropertyId.Size], store.Of(PropertyView.LargeRows));
    }

    [Fact]
    public void APropertyAddedGoesToTheEndOfItsViewAlone()
    {
        using var scratch = new ScratchFolder();
        var store = new ViewProperties(scratch.Folder("data"));

        Assert.True(store.Add(PropertyView.List, ViewPropertyId.Size));
        Assert.True(store.Add(PropertyView.List, ViewPropertyId.Modified));
        Assert.False(store.Add(PropertyView.List, ViewPropertyId.Size));

        Assert.Equal([ViewPropertyId.Name, ViewPropertyId.Size, ViewPropertyId.Modified], store.Of(PropertyView.List));
        Assert.Equal([ViewPropertyId.Type, ViewPropertyId.Size], store.Of(PropertyView.LargeRows));
    }

    [Fact]
    public void APropertyRemovedLeavesTheOthersInTheirOrder()
    {
        using var scratch = new ScratchFolder();
        var store = new ViewProperties(scratch.Folder("data"));
        store.Set(PropertyView.List, [ViewPropertyId.Modified, ViewPropertyId.Type, ViewPropertyId.Size]);

        Assert.True(store.Remove(PropertyView.List, ViewPropertyId.Type));
        Assert.False(store.Remove(PropertyView.List, ViewPropertyId.Type));

        Assert.Equal([ViewPropertyId.Name, ViewPropertyId.Modified, ViewPropertyId.Size], store.Of(PropertyView.List));
    }

    [Fact]
    public void NameCannotBeRemovedFromTheListNorAddedToTheLargeRows()
    {
        using var scratch = new ScratchFolder();
        var store = new ViewProperties(scratch.Folder("data"));

        Assert.False(store.Remove(PropertyView.List, ViewPropertyId.Name));
        Assert.False(store.Add(PropertyView.LargeRows, ViewPropertyId.Name));
        store.Set(PropertyView.List, [ViewPropertyId.Size]);
        store.Set(PropertyView.LargeRows, [ViewPropertyId.Name, ViewPropertyId.Type]);

        Assert.Equal([ViewPropertyId.Name, ViewPropertyId.Size], store.Of(PropertyView.List));
        Assert.Equal([ViewPropertyId.Type], store.Of(PropertyView.LargeRows));
    }

    [Fact]
    public void TogglingAddsThenRemoves()
    {
        using var scratch = new ScratchFolder();
        var store = new ViewProperties(scratch.Folder("data"));

        Assert.True(store.Toggle(PropertyView.List, ItemProperty.TagsId));
        Assert.True(store.Shows(PropertyView.List, ItemProperty.TagsId));
        Assert.False(store.Toggle(PropertyView.List, ItemProperty.TagsId));
        Assert.False(store.Shows(PropertyView.List, ItemProperty.TagsId));
    }

    [Fact]
    public void TheChoiceOfEachViewIsReadAgainAfterARestart()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        var store = new ViewProperties(data);
        store.Add(PropertyView.List, ViewPropertyId.Modified);
        store.Add(PropertyView.List, ItemProperty.MarkId);
        store.Remove(PropertyView.LargeRows, ViewPropertyId.Size);
        store.Add(PropertyView.LargeRows, ItemProperty.DescriptionId);

        var again = new ViewProperties(data);

        Assert.Equal([ViewPropertyId.Name, ViewPropertyId.Modified, ItemProperty.MarkId], again.Of(PropertyView.List));
        Assert.Equal([ViewPropertyId.Type, ItemProperty.DescriptionId], again.Of(PropertyView.LargeRows));
        Assert.False(File.Exists(again.FilePath + ".tmp"));
    }

    [Fact]
    public void AChoiceThatEmptiesTheLargeRowsIsKeptEmpty()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        var store = new ViewProperties(data);
        store.Set(PropertyView.LargeRows, []);

        Assert.Empty(new ViewProperties(data).Of(PropertyView.LargeRows));
    }

    [Fact]
    public void AFileThatCannotBeReadGivesTheDefaultsAndIsSetAside()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        File.WriteAllText(Path.Combine(data, ViewProperties.FileName), "{ not json");

        var store = new ViewProperties(data);

        Assert.Equal([ViewPropertyId.Name], store.Of(PropertyView.List));
        Assert.Equal([ViewPropertyId.Type, ViewPropertyId.Size], store.Of(PropertyView.LargeRows));
        Assert.True(File.Exists(store.FilePath + ".bad"));
        store.Add(PropertyView.List, ViewPropertyId.Size);
        Assert.Contains(ViewPropertyId.Size, new ViewProperties(data).Of(PropertyView.List));
    }

    [Fact]
    public void AFileWithoutAViewKeepsThatViewsDefaults()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        File.WriteAllText(Path.Combine(data, ViewProperties.FileName), """{ "list": ["size"] }""");

        var store = new ViewProperties(data);

        Assert.Equal([ViewPropertyId.Name, ViewPropertyId.Size], store.Of(PropertyView.List));
        Assert.Equal([ViewPropertyId.Type, ViewPropertyId.Size], store.Of(PropertyView.LargeRows));
    }

    [Fact]
    public void EveryPropertyAViewCanShowIsOfferedWithThePersonsOwn()
    {
        using var scratch = new ScratchFolder();
        var properties = new ItemPropertyStore(scratch.Folder("data"));
        ItemProperty seen = properties.Create("Seen", out _)!;

        Assert.Equal(
            [ViewPropertyId.Modified, ViewPropertyId.Type, ViewPropertyId.Size,
             ItemProperty.MarkId, ItemProperty.TagsId, ItemProperty.DescriptionId, seen.Id],
            ViewProperties.Offered(properties));
    }

    [Fact]
    public void AChangeIsToldWithItsView()
    {
        using var scratch = new ScratchFolder();
        var store = new ViewProperties(scratch.Folder("data"));
        var told = new List<PropertyView>();
        store.Changed += told.Add;

        store.Add(PropertyView.LargeRows, ViewPropertyId.Modified);
        store.Add(PropertyView.LargeRows, ViewPropertyId.Modified);

        Assert.Equal([PropertyView.LargeRows], told);
    }

    [Fact]
    public void HideExtensionsIsOffUntilChosenAndIsKeptAcrossARestart()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        var store = new ViewProperties(data);
        int told = 0;
        store.HideExtensionsChanged += () => told++;
        Assert.False(store.HideExtensions);

        store.HideExtensions = true;
        store.HideExtensions = true;

        Assert.Equal(1, told);
        var again = new ViewProperties(data);
        Assert.True(again.HideExtensions);
        Assert.Equal([ViewPropertyId.Name], again.Of(PropertyView.List));
    }

    [Fact]
    public void ChoosingAPropertyKeepsTheHiddenExtensionsChoice()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        var store = new ViewProperties(data);
        store.HideExtensions = true;

        store.Add(PropertyView.List, ViewPropertyId.Size);

        Assert.True(new ViewProperties(data).HideExtensions);
    }
}
