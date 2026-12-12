using Xunit;
using System.Text.Json;

namespace Deckle.Folders.Cli.Tests;

// labels list, mark set, mark list on a temporary data root.
[Trait("Category", "integration")]
public sealed class LabelsAndMarkCommandTests
{
    static string[] Strings(JsonElement array) => [.. array.EnumerateArray().Select(e => e.GetString()!)];

    [Fact]
    public void LabelsListGivesEveryLabelGivenAnywhereInOrder()
    {
        using var run = new CommandRun();
        run.Ok("props", "add-label", "--path", run.File("a.jpg"), "--property", "tags", "--label", "zoo");
        run.Ok("props", "add-label", "--path", run.File("b.jpg"), "--property", "tags", "--label", "Anna");
        run.Ok("props", "remove-label", "--path", run.File("b.jpg"), "--property", "tags", "--label", "anna");

        JsonElement root = run.Ok("labels", "list", "--property", "tags");

        Assert.Equal(["Anna", "zoo"], Strings(root.GetProperty("labels")));
        Assert.Equal("tags", root.GetProperty("property").GetProperty("id").GetString());
    }

    [Fact]
    public void LabelsListOfADescriptionOrAnUnknownPropertyFails()
    {
        using var run = new CommandRun();

        Assert.Contains("not a labels property", run.Fails("labels", "list", "--property", "description").Reason);
        Assert.Equal("The property is not known.", run.Fails("labels", "list", "--property", "nope").Error);
    }

    [Fact]
    public void MarkSetKeepsDeletesAndClears()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");

        Assert.Equal("keep", run.Ok("mark", "set", "--path", file, "--mark", "keep").GetProperty("mark").GetString());
        Assert.Equal("delete", run.Ok("mark", "set", "--path", file, "--mark", "DELETE").GetProperty("mark").GetString());
        Assert.Single(run.Ok("mark", "list", "--folder", run.Folder).GetProperty("files").EnumerateArray());
        run.Ok("mark", "set", "--path", file, "--mark", "none");

        Assert.Empty(run.Ok("mark", "list", "--folder", run.Folder).GetProperty("files").EnumerateArray());
    }

    [Fact]
    public void MarkSetRefusesAFolderAnUnknownMarkAndAMissingFile()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");

        Assert.Equal("The path is not a file.", run.Fails("mark", "set", "--path", run.Folder, "--mark", "keep").Error);
        Assert.Contains("use keep, delete or none", run.Fails("mark", "set", "--path", file, "--mark", "star").Reason);
        Assert.Equal("The file or folder was not found.", run.Fails("mark", "set", "--path", file + ".gone", "--mark", "keep").Error);
    }

    [Fact]
    public void MarkListGivesTheMarkedFilesAndTheCounts()
    {
        using var run = new CommandRun();
        run.Ok("mark", "set", "--path", run.File("b.jpg"), "--mark", "delete");
        run.Ok("mark", "set", "--path", run.File("a.jpg"), "--mark", "keep");
        run.File("c.jpg");

        JsonElement root = run.Ok("mark", "list", "--folder", run.Folder);

        JsonElement[] files = [.. root.GetProperty("files").EnumerateArray()];
        Assert.Equal(["a.jpg", "b.jpg"], files.Select(f => f.GetProperty("name").GetString()));
        Assert.Equal(["keep", "delete"], files.Select(f => f.GetProperty("mark").GetString()));
        Assert.Equal(1, root.GetProperty("counts").GetProperty("keep").GetInt32());
        Assert.Equal(1, root.GetProperty("counts").GetProperty("delete").GetInt32());
        Assert.Equal(1, root.GetProperty("counts").GetProperty("unmarked").GetInt32());
    }

    [Fact]
    public void MarkListOfAMissingFolderFails()
    {
        using var run = new CommandRun();

        Assert.Equal("The path is not a folder.", run.Fails("mark", "list", "--folder", Path.Combine(run.Root, "none")).Error);
    }
}
