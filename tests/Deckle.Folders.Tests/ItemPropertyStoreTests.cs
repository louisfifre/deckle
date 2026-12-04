using Xunit;

namespace Deckle.Folders.Tests;

// The properties of files and folders: the person's own, the labels offered
// again across items, the mark that takes one of two, the description that
// stays where it was, and the file that survives a restart or a corruption.
[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class ItemPropertyStoreTests
{
    static readonly DateTimeOffset Written = new(2026, 11, 15, 10, 30, 0, TimeSpan.FromHours(1));

    static ItemPropertyValue Value(ItemPropertyStore store, string path, string id) =>
        store.Read(path).Single().Properties.Single(p => p.Property.Id == id);

    [Fact]
    public void APropertyOfThePersonsOwnIsCreatedByNameAndOffersLabels()
    {
        using var scratch = new ScratchFolder();
        string file = scratch.File("x", "a.txt");
        var store = new ItemPropertyStore(scratch.Folder("data"));

        ItemProperty? seen = store.Create("  Seen ", out PropertyRefusal refusal);

        Assert.NotNull(seen);
        Assert.Equal(PropertyRefusal.None, refusal);
        Assert.Equal("Seen", seen.Name);
        Assert.Equal(PropertyKind.Labels, seen.Kind);
        Assert.False(seen.BuiltIn);
        Assert.Contains(seen, store.Properties());
        Assert.False(Value(store, file, seen.Id).HasValue);
    }

    [Fact]
    public void ALabelFollowsARenamedFileAndSurvivesARestart()
    {
        using var scratch = new ScratchFolder();
        string from = scratch.File("x", "a.txt");
        string to = scratch.File("x", "b.txt");
        var store = new ItemPropertyStore(scratch.Folder("data"));
        store.AddLabel(from, ItemProperty.TagsId, "Anna");

        store.Renamed([(from, to)]);

        Assert.True(Value(store, to, ItemProperty.TagsId).HasValue);
        Assert.False(Value(store, from, ItemProperty.TagsId).HasValue);
        Assert.True(Value(new ItemPropertyStore(scratch.Folder("data")), to, ItemProperty.TagsId).HasValue);
    }

    [Theory]
    [InlineData("", PropertyRefusal.EmptyName)]
    [InlineData("   ", PropertyRefusal.EmptyName)]
    [InlineData("description", PropertyRefusal.BuiltInName)]
    [InlineData(" TAGS ", PropertyRefusal.BuiltInName)]
    [InlineData("Mark", PropertyRefusal.BuiltInName)]
    public void AnEmptyNameOrABuiltInNameIsRefused(string name, PropertyRefusal expected)
    {
        using var scratch = new ScratchFolder();
        var store = new ItemPropertyStore(scratch.Folder("data"));

        Assert.Null(store.Create(name, out PropertyRefusal refusal));
        Assert.Equal(expected, refusal);
    }

    [Fact]
    public void ANameIsUniqueIgnoringCase()
    {
        using var scratch = new ScratchFolder();
        var store = new ItemPropertyStore(scratch.Folder("data"));
        Assert.NotNull(store.Create("Seen", out _));

        Assert.Null(store.Create(" sEEN", out PropertyRefusal refusal));
        Assert.Equal(PropertyRefusal.NameTaken, refusal);
    }

    [Fact]
    public void LabelsAreAddedAndRemovedAndStayOffered()
    {
        using var scratch = new ScratchFolder();
        string file = scratch.File("x", "a.txt");
        var store = new ItemPropertyStore(scratch.Folder("data"));
        ItemProperty seen = store.Create("Seen", out _)!;

        Assert.Equal("yes", store.AddLabel(file, seen.Id, " yes "));
        Assert.Equal(["yes"], Value(store, file, seen.Id).Labels);
        Assert.True(Value(store, file, seen.Id).HasValue);

        Assert.True(store.RemoveLabel(file, seen.Id, "yes"));
        Assert.False(Value(store, file, seen.Id).HasValue);
        Assert.Equal(["yes"], store.LabelsOffered(seen.Id));
        Assert.False(store.RemoveLabel(file, seen.Id, "yes"));
    }

    [Fact]
    public void ALabelGivenToOneFileIsOfferedAgainForAnother_InAlphabeticalOrder()
    {
        using var scratch = new ScratchFolder();
        string a = scratch.File("x", "a.txt");
        string b = scratch.File("x", "b.txt");
        var store = new ItemPropertyStore(scratch.Folder("data"));

        store.AddLabel(a, ItemProperty.TagsId, "zebra");
        store.AddLabel(a, ItemProperty.TagsId, "Apple");
        store.AddLabel(b, ItemProperty.TagsId, "mango");

        Assert.Equal(["Apple", "mango", "zebra"], store.LabelsOffered(ItemProperty.TagsId));
    }

    [Fact]
    public void ALabelUnderAnotherCaseReusesTheExistingOne()
    {
        using var scratch = new ScratchFolder();
        string a = scratch.File("x", "a.txt");
        string b = scratch.File("x", "b.txt");
        var store = new ItemPropertyStore(scratch.Folder("data"));
        store.AddLabel(a, ItemProperty.TagsId, "Holiday");

        Assert.Equal("Holiday", store.AddLabel(b, ItemProperty.TagsId, "HOLIDAY"));

        Assert.Equal(["Holiday"], store.LabelsOffered(ItemProperty.TagsId));
        Assert.Equal(["Holiday"], Value(store, b, ItemProperty.TagsId).Labels);
    }

    [Fact]
    public void TagsTakeASecondValueAndAFolderCarriesLabelsToo()
    {
        using var scratch = new ScratchFolder();
        string folder = scratch.Folder("Shoot");
        var store = new ItemPropertyStore(scratch.Folder("data"));

        store.AddLabel(folder, ItemProperty.TagsId, "work");
        store.AddLabel(folder, ItemProperty.TagsId, "2026");

        Assert.Equal(["2026", "work"], Value(store, folder, ItemProperty.TagsId).Labels);
    }

    [Fact]
    public void AnEmptyLabelOrALabelOnATextOrMarkPropertyIsRefused()
    {
        using var scratch = new ScratchFolder();
        string file = scratch.File("x", "a.txt");
        var store = new ItemPropertyStore(scratch.Folder("data"));

        Assert.Null(store.AddLabel(file, ItemProperty.TagsId, "  "));
        Assert.Null(store.AddLabel(file, ItemProperty.DescriptionId, "x"));
        Assert.Null(store.AddLabel(file, ItemProperty.MarkId, "Keep"));
        Assert.Null(store.AddLabel(file, "no-such-property", "x"));
    }

    [Fact]
    public void AMarkIsKeepOrDeleteAndOneAtMost()
    {
        using var scratch = new ScratchFolder();
        string file = scratch.File("x", "Shoot", "a.NEF");
        var store = new ItemPropertyStore(scratch.Folder("data"));

        Assert.True(store.SetMark(file, FileMark.Keep));
        Assert.Equal([MarkLabels.Keep], Value(store, file, ItemProperty.MarkId).Labels);

        Assert.True(store.SetMark(file, FileMark.Delete));
        Assert.Equal([MarkLabels.Delete], Value(store, file, ItemProperty.MarkId).Labels);

        Assert.True(store.SetMark(file, FileMark.None));
        Assert.False(Value(store, file, ItemProperty.MarkId).HasValue);
    }

    [Fact]
    public void AFolderHasNoMark()
    {
        using var scratch = new ScratchFolder();
        string folder = scratch.Folder("Shoot", "Sub");
        string file = scratch.File("x", "Shoot", "a.NEF");
        var store = new ItemPropertyStore(scratch.Folder("data"));

        Assert.False(store.SetMark(folder, FileMark.Keep));
        Assert.DoesNotContain(store.Read(folder).Single().Properties, p => p.Property.Id == ItemProperty.MarkId);
        Assert.Contains(store.Read(file).Single().Properties, p => p.Property.Id == ItemProperty.MarkId);
    }

    [Fact]
    public void TheMarkIsTheOneTheMarkStoreKeepsAndTheDescriptionTheOneTheDescriptionStoreKeeps()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        string file = scratch.File("x", "Shoot", "DSC_0001.NEF");
        new FileMarkStore(data, shoot).Mark("DSC_0001.NEF", FileMark.Keep);
        new ItemDescriptionStore(data, shoot).Set("DSC_0001.NEF", new PhotoDescription("Un chat.", "vision-model", Written));
        var store = new ItemPropertyStore(data);

        Assert.Equal([MarkLabels.Keep], Value(store, file, ItemProperty.MarkId).Labels);
        ItemPropertyValue description = Value(store, file, ItemProperty.DescriptionId);
        Assert.Equal("Un chat.", description.Text);
        Assert.Equal("vision-model", description.Model);

        store.SetMark(file, FileMark.Delete);
        Assert.Equal(FileMark.Delete, new FileMarkStore(data, shoot).MarkOf("DSC_0001.NEF"));
    }

    [Fact]
    public void ADescriptionServesAnyFileOrFolder_AModelsKeepsSayingSoAndTheTypedOneReplacesIt()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string doc = scratch.File("x", "Docs", "notes.txt");
        string sub = scratch.Folder("Docs", "Sub");
        var store = new ItemPropertyStore(data);

        Assert.False(Value(store, doc, ItemProperty.DescriptionId).HasValue);
        store.SetDescription(doc, new PhotoDescription("Notes de réunion.", "model-a", Written));
        Assert.Equal("model-a", Value(store, doc, ItemProperty.DescriptionId).Model);

        store.SetDescription(doc, "My own words", Written);
        ItemPropertyValue typed = Value(new ItemPropertyStore(data), doc, ItemProperty.DescriptionId);
        Assert.Equal("My own words", typed.Text);
        Assert.Equal("", typed.Model);

        store.SetDescription(sub, "A folder", Written);
        Assert.Equal("A folder", Value(store, sub, ItemProperty.DescriptionId).Text);

        store.SetDescription(doc, "", Written);
        Assert.False(Value(store, doc, ItemProperty.DescriptionId).HasValue);
    }

    [Fact]
    public void ADescriptionAModelWroteIsStillTheModelsWhenTheSameTextIsSavedAgain()
    {
        using var scratch = new ScratchFolder();
        string doc = scratch.File("x", "Docs", "notes.txt");
        var store = new ItemPropertyStore(scratch.Folder("data"));
        store.SetDescription(doc, new PhotoDescription("Notes de réunion.", "model-a", Written));

        store.SetDescription(doc, "  Notes de réunion. ", Written.AddDays(1));
        Assert.Equal("model-a", Value(store, doc, ItemProperty.DescriptionId).Model);

        store.SetDescription(doc, "Notes de réunion, revues.", Written.AddDays(1));
        Assert.Equal("", Value(store, doc, ItemProperty.DescriptionId).Model);
    }

    [Fact]
    public void ReadManyGivesTheLabelsOfAnyItemAndTheMarkOnlyWhenEveryFileSharesIt()
    {
        using var scratch = new ScratchFolder();
        string a = scratch.File("x", "Docs", "a.txt");
        string b = scratch.File("x", "Docs", "b.txt");
        string folder = scratch.Folder("Docs", "Sub");
        var store = new ItemPropertyStore(scratch.Folder("data"));
        store.AddLabel(a, ItemProperty.TagsId, "work");
        store.AddLabel(b, ItemProperty.TagsId, "home");
        store.AddLabel(folder, ItemProperty.TagsId, "work");
        store.SetDescription(a, "Only a", Written);
        store.SetMark(a, FileMark.Keep);
        store.SetMark(b, FileMark.Keep);

        ItemPropertyValue Many(string id, params string[] paths) =>
            store.ReadMany(paths).Single().Properties.Single(p => p.Property.Id == id);

        Assert.Equal(["home", "work"], Many(ItemProperty.TagsId, a, b, folder).Labels);
        Assert.False(Many(ItemProperty.DescriptionId, a, b).HasValue);
        Assert.Equal([MarkLabels.Keep], Many(ItemProperty.MarkId, a, b, folder).Labels);

        store.SetMark(b, FileMark.Delete);
        Assert.False(Many(ItemProperty.MarkId, a, b).HasValue);
        Assert.DoesNotContain(store.ReadMany([folder, scratch.Folder("Docs", "Other")]).Single().Properties,
            p => p.Property.Id == ItemProperty.MarkId);
    }

    [Fact]
    public void ReadListsEveryPropertyInOneGroupFlaggedEmptyWhenWithoutValue()
    {
        using var scratch = new ScratchFolder();
        string file = scratch.File("x", "a.txt");
        var store = new ItemPropertyStore(scratch.Folder("data"));
        ItemProperty seen = store.Create("Seen", out _)!;
        store.AddLabel(file, ItemProperty.TagsId, "work");

        PropertyGroup group = Assert.Single(store.Read(file));

        Assert.Equal(
            [ItemProperty.DescriptionId, ItemProperty.TagsId, seen.Id, ItemProperty.MarkId],
            group.Properties.Select(p => p.Property.Id));
        Assert.Equal([false, true, false, false], group.Properties.Select(p => p.HasValue));
    }

    [Fact]
    public void PropertiesLabelsAndValuesComeBackAfterARestart()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string file = scratch.File("x", "a.txt");
        string folder = scratch.Folder("Shoot");
        var store = new ItemPropertyStore(data);
        ItemProperty seen = store.Create("Seen", out _)!;
        store.AddLabel(file, seen.Id, "yes");
        store.AddLabel(file, ItemProperty.TagsId, "work");
        store.AddLabel(folder, ItemProperty.TagsId, "Done");
        store.RemoveLabel(folder, ItemProperty.TagsId, "Done");

        var reread = new ItemPropertyStore(data);

        Assert.Contains(reread.Properties(), p => p.Id == seen.Id && p.Name == "Seen");
        Assert.Equal(["yes"], Value(reread, file, seen.Id).Labels);
        Assert.Equal(["work"], Value(reread, file, ItemProperty.TagsId).Labels);
        Assert.Equal(["Done", "work"], reread.LabelsOffered(ItemProperty.TagsId));
        Assert.False(Value(reread, folder, ItemProperty.TagsId).HasValue);
        Assert.False(File.Exists(reread.FilePath + ".tmp"));
    }

    [Fact]
    public void ACorruptedFileIsSetAsideAndTheStoreStartsEmpty()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string file = scratch.File("x", "a.txt");
        string path = Path.Combine(data, ItemPropertyStore.FileName);
        File.WriteAllText(path, "{ not json");

        var store = new ItemPropertyStore(data);

        Assert.Empty(store.LabelsOffered(ItemProperty.TagsId));
        Assert.Equal("{ not json", File.ReadAllText(path + ".bad"));
        store.AddLabel(file, ItemProperty.TagsId, "work");
        Assert.Equal("{ not json", File.ReadAllText(path + ".bad"));
        Assert.Equal(["work"], Value(new ItemPropertyStore(data), file, ItemProperty.TagsId).Labels);
    }

    [Fact]
    public void TheFileIsPlainJsonThatAnAgentCanWrite()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string file = scratch.File("x", "a.txt");
        string json = $$"""
            { "version": 1,
              "properties": [ { "id": "p-seen", "name": "Seen" } ],
              "labels": { "p-seen": ["yes"] },
              "items": { {{System.Text.Json.JsonSerializer.Serialize(file)}}: { "p-seen": ["yes"], "tags": ["Work"] } } }
            """;
        File.WriteAllText(Path.Combine(data, ItemPropertyStore.FileName), json);

        var store = new ItemPropertyStore(data);

        Assert.Equal(["yes"], Value(store, file, "p-seen").Labels);
        Assert.Equal(["Work"], Value(store, file, ItemProperty.TagsId).Labels);
        Assert.Equal(["Work"], store.LabelsOffered(ItemProperty.TagsId));
    }
}
