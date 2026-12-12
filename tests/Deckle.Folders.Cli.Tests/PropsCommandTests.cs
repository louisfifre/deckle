using Xunit;
using System.Text.Json;

namespace Deckle.Folders.Cli.Tests;

// props get, set-text, add-label, remove-label, create on a temporary data root.
[Trait("Category", "integration")]
public sealed class PropsCommandTests
{
    static JsonElement Property(JsonElement root, string id) =>
        root.GetProperty("properties").EnumerateArray().Single(p => p.GetProperty("id").GetString() == id);

    [Fact]
    public void GetListsEveryPropertyOfAFileAndFlagsTheEmptyOnes()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");

        JsonElement root = run.Ok("props", "get", "--path", file);

        Assert.Equal("file", root.GetProperty("kind").GetString());
        Assert.Equal(["description", "tags", "mark"], root.GetProperty("properties").EnumerateArray().Select(p => p.GetProperty("id").GetString()));
        Assert.All(root.GetProperty("properties").EnumerateArray(), p => Assert.True(p.GetProperty("empty").GetBoolean()));
    }

    [Fact]
    public void GetOfAFolderHasNoMark()
    {
        using var run = new CommandRun();

        JsonElement root = run.Ok("props", "get", "--path", run.Folder);

        Assert.Equal("folder", root.GetProperty("kind").GetString());
        Assert.DoesNotContain(root.GetProperty("properties").EnumerateArray(), p => p.GetProperty("id").GetString() == "mark");
    }

    [Fact]
    public void SetTextWritesTheDescriptionAndGetReadsItBack()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");

        JsonElement set = run.Ok("props", "set-text", "--path", file, "--property", "description", "--value", "Anna on the pier, été");
        JsonElement description = Property(run.Ok("props", "get", "--path", file), "description");

        Assert.Equal("Anna on the pier, été", set.GetProperty("value").GetProperty("text").GetString());
        Assert.Equal("Anna on the pier, été", description.GetProperty("text").GetString());
        Assert.False(description.GetProperty("empty").GetBoolean());
        Assert.Equal("", description.GetProperty("model").GetString());
    }

    [Fact]
    public void SetTextWithEmptyValueRemovesTheDescription()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");
        run.Ok("props", "set-text", "--path", file, "--property", "Description", "--value", "x");

        run.Ok("props", "set-text", "--path", file, "--property", "description", "--value", "");

        Assert.True(Property(run.Ok("props", "get", "--path", file), "description").GetProperty("empty").GetBoolean());
    }

    [Fact]
    public void SetTextRefusesAPropertyThatHoldsLabels()
    {
        using var run = new CommandRun();

        var (error, reason) = run.Fails("props", "set-text", "--path", run.File("a.jpg"), "--property", "tags", "--value", "x");

        Assert.Equal("The property does not take this.", error);
        Assert.Contains("not a text property", reason);
    }

    [Fact]
    public void AddLabelGivesTagsAndAPropertyOfTheOwnByIdOrName()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");
        string id = run.Ok("props", "create", "--name", "Seen").GetProperty("property").GetProperty("id").GetString()!;

        run.Ok("props", "add-label", "--path", file, "--property", "Tags", "--label", "holiday");
        run.Ok("props", "add-label", "--path", file, "--property", id, "--label", "yes");
        JsonElement byName = run.Ok("props", "add-label", "--path", file, "--property", "seen", "--label", "maybe");

        JsonElement get = run.Ok("props", "get", "--path", file);
        Assert.Equal(["holiday"], Property(get, "tags").GetProperty("labels").EnumerateArray().Select(l => l.GetString()));
        Assert.Equal(["maybe", "yes"], Property(get, id).GetProperty("labels").EnumerateArray().Select(l => l.GetString()));
        Assert.Equal(["maybe", "yes"], byName.GetProperty("value").GetProperty("labels").EnumerateArray().Select(l => l.GetString()));
    }

    [Fact]
    public void AddLabelAcceptsAFolder()
    {
        using var run = new CommandRun();

        run.Ok("props", "add-label", "--path", run.Folder, "--property", "tags", "--label", "trip");

        Assert.Equal(["trip"], Property(run.Ok("props", "get", "--path", run.Folder), "tags").GetProperty("labels").EnumerateArray().Select(l => l.GetString()));
    }

    [Fact]
    public void RemoveLabelTakesItOffAndRefusesALabelNotCarried()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");
        run.Ok("props", "add-label", "--path", file, "--property", "tags", "--label", "holiday");

        run.Ok("props", "remove-label", "--path", file, "--property", "tags", "--label", "HOLIDAY");
        var (error, reason) = run.Fails("props", "remove-label", "--path", file, "--property", "tags", "--label", "holiday");

        Assert.True(Property(run.Ok("props", "get", "--path", file), "tags").GetProperty("empty").GetBoolean());
        Assert.Equal("The label was not changed.", error);
        Assert.Contains("does not carry the label", reason);
    }

    [Fact]
    public void AddLabelRefusesTheMarkAnEmptyLabelAndAnUnknownProperty()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");

        Assert.Contains("mark set", run.Fails("props", "add-label", "--path", file, "--property", "mark", "--label", "Keep").Reason);
        Assert.Equal("The label is empty.", run.Fails("props", "add-label", "--path", file, "--property", "tags", "--label", "  ").Reason);
        var (error, reason) = run.Fails("props", "add-label", "--path", file, "--property", "nope", "--label", "x");
        Assert.Equal("The property is not known.", error);
        Assert.Contains("description, tags", reason);
    }

    [Fact]
    public void CreateMakesAPropertyThatGetListsAndRefusesBadNames()
    {
        using var run = new CommandRun();

        JsonElement created = run.Ok("props", "create", "--name", "  Seen ").GetProperty("property");
        JsonElement listed = Property(run.Ok("props", "get", "--path", run.File("a.jpg")), created.GetProperty("id").GetString()!);

        Assert.Equal("Seen", created.GetProperty("name").GetString());
        Assert.Equal("labels", created.GetProperty("kind").GetString());
        Assert.False(created.GetProperty("builtIn").GetBoolean());
        Assert.Equal("Seen", listed.GetProperty("name").GetString());
        Assert.Contains("exists already", run.Fails("props", "create", "--name", "SEEN").Reason);
        Assert.Contains("exists already", run.Fails("props", "create", "--name", "tags").Reason);
        Assert.Equal("The name is empty.", run.Fails("props", "create", "--name", " ").Reason);
    }

    [Fact]
    public void WhatTheCommandsWriteIsInTheStoreTheAppReads()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");
        run.Ok("props", "add-label", "--path", file, "--property", "tags", "--label", "holiday");
        run.Ok("props", "set-text", "--path", file, "--property", "description", "--value", "A pier");
        run.Ok("mark", "set", "--path", file, "--mark", "keep");

        var store = new ItemPropertyStore(run.DataRoot);
        ItemPropertyValue[] values = [.. store.Read(file).Single().Properties];

        Assert.Equal("A pier", values.Single(v => v.Property.Id == "description").Text);
        Assert.Equal(["holiday"], values.Single(v => v.Property.Id == "tags").Labels);
        Assert.Equal(["Keep"], values.Single(v => v.Property.Id == "mark").Labels);
    }

    [Fact]
    public void ACommandOnAMissingPathFailsWithoutWriting()
    {
        using var run = new CommandRun();
        string missing = Path.Combine(run.Folder, "none.jpg");

        var (error, reason) = run.Fails("props", "get", "--path", missing);

        Assert.Equal("The file or folder was not found.", error);
        Assert.Contains("Nothing exists", reason);
        Assert.False(File.Exists(Path.Combine(run.DataRoot, ItemPropertyStore.FileName)));
    }
}
