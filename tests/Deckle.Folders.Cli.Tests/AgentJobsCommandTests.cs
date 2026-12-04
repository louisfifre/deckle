using Xunit;
using System.Text.Json;

namespace Deckle.Folders.Cli.Tests;

// describe, rename and sort through the handler, with a fake model, a fake
// date taken and a Recycle Bin that sets files aside.
[Trait("Category", "integration")]
public sealed class AgentJobsCommandTests
{
    [Fact]
    public void DescribeAPhotoStoresADescriptionWrittenByTheModel()
    {
        using var run = new CommandRun();
        string photo = run.File("a.jpg");

        string[] lines = run.Lines("describe", "--path", photo);

        Assert.Equal("""{"done":0,"total":1}""", lines[0]);
        Assert.Equal("""{"done":1,"total":1}""", lines[1]);
        PhotoDescription stored = new ItemDescriptionStore(run.DataRoot, run.Folder).DescriptionOf("a.jpg")!;
        Assert.Equal("A fake a.jpg", stored.Text);
        Assert.True(stored.WrittenByModel);
        Assert.Equal("fake-model", JsonDocument.Parse(lines[^1]).RootElement.GetProperty("model").GetString());
    }

    [Fact]
    public void DescribeAFolderDescribesWhatHasNoDescriptionAndReportsProgress()
    {
        using var run = new CommandRun();
        run.File("a.jpg");
        run.File("b.jpg");
        run.File("notes.txt");
        run.Ok("props", "set-text", "--path", Path.Combine(run.Folder, "a.jpg"), "--property", "description", "--value", "mine");

        string[] lines = run.Lines("describe", "--folder", run.Folder);

        Assert.Equal(["b.jpg"], run.Describer.Described);
        Assert.Equal("""{"done":1,"total":2}""", lines[0]);
        Assert.Equal("""{"done":2,"total":2}""", lines[^2]);
        JsonElement last = JsonDocument.Parse(lines[^1]).RootElement;
        Assert.Equal(2, last.GetProperty("described").GetInt32());
        var store = new ItemDescriptionStore(run.DataRoot, run.Folder);
        Assert.False(store.DescriptionOf("a.jpg")!.WrittenByModel);
        Assert.True(store.DescriptionOf("b.jpg")!.WrittenByModel);
    }

    [Fact]
    public void DescribeFailsInWordsWhenTheModelIsMissingAndTouchesNothing()
    {
        using var run = new CommandRun();
        string photo = run.File("a.jpg");
        run.Describer.NotReady = PhotoDescriptionFailure.NoModelChosen;

        (string error, string reason) = run.Fails("describe", "--path", photo);

        Assert.Equal("The photo was not described.", error);
        Assert.Contains("No model is chosen", reason);
        Assert.Empty(run.Describer.Described);
        Assert.Null(new ItemDescriptionStore(run.DataRoot, run.Folder).DescriptionOf("a.jpg"));
        Assert.Contains("No model is chosen", run.Fails("describe", "--folder", run.Folder).Reason);
    }

    [Fact]
    public void DescribeSaysWhyAPhotoFailed()
    {
        using var run = new CommandRun();
        string photo = run.File("a.jpg");
        run.Describer.Fails = PhotoDescriptionFailure.PhotoUnreadable;

        Assert.Equal("The photo could not be read as a picture.", run.Fails("describe", "--path", photo).Reason);
    }

    [Fact]
    public void DescribeWantsAPhotoAndExactlyOneOfPathAndFolder()
    {
        using var run = new CommandRun();
        string text = run.File("notes.txt");

        Assert.Equal("Give --path or --folder, one of them.", run.Fails("describe").Reason);
        Assert.Equal("Give --path or --folder, one of them.", run.Fails("describe", "--path", text, "--folder", run.Folder).Reason);
        Assert.Contains("is not a photo", run.Fails("describe", "--path", text).Reason);
        Assert.Contains("is not a photo", run.Fails("describe", "--path", run.Folder).Reason);
    }

    [Fact]
    public void RenamePlanPrintsTheDateFirstPlanAndWhatItSkipsWithoutMovingAnything()
    {
        using var run = new CommandRun();
        run.File("a.jpg");
        run.File("b.jpg");
        run.File("c.jpg");
        run.Taken["a.jpg"] = new DateTime(2026, 6, 14, 15, 42, 7);
        run.Taken["c.jpg"] = new DateTime(2026, 6, 14, 15, 42, 7);

        JsonElement plan = run.Ok("rename", "plan", "--folder", run.Folder);

        Assert.False(plan.GetProperty("applied").GetBoolean());
        Assert.Equal(["2026-06-14_154207_a.jpg", "2026-06-14_154207_c.jpg"],
            plan.GetProperty("renames").EnumerateArray().Select(r => r.GetProperty("newName").GetString()!));
        JsonElement skipped = plan.GetProperty("skipped").EnumerateArray().Single();
        Assert.Equal("b.jpg", skipped.GetProperty("name").GetString());
        Assert.Equal("The file holds no date taken.", skipped.GetProperty("reason").GetString());
        Assert.True(File.Exists(Path.Combine(run.Folder, "a.jpg")));
    }

    [Fact]
    public void RenamePlanTakesOnlyTheFilesNamedAndRefusesAnotherName()
    {
        using var run = new CommandRun();
        run.File("a.jpg");
        run.File("c.jpg");
        run.Taken["a.jpg"] = new DateTime(2026, 6, 14, 15, 42, 7);
        run.Taken["c.jpg"] = new DateTime(2026, 6, 14, 15, 42, 8);

        JsonElement plan = run.Ok("rename", "plan", "--folder", run.Folder, "--files", "c.jpg");

        Assert.Equal(["c.jpg"], plan.GetProperty("renames").EnumerateArray().Select(r => r.GetProperty("name").GetString()!));
        Assert.Contains("is not a photo of", run.Fails("rename", "plan", "--folder", run.Folder, "--files", "c.jpg,nope.jpg").Reason);
    }

    [Fact]
    public void RenameApplyWithoutConfirmChangesNothing()
    {
        using var run = new CommandRun();
        run.File("a.jpg");
        run.Taken["a.jpg"] = new DateTime(2026, 6, 14, 15, 42, 7);

        JsonElement printed = run.Ok("rename", "apply", "--folder", run.Folder);

        Assert.False(printed.GetProperty("applied").GetBoolean());
        Assert.True(File.Exists(Path.Combine(run.Folder, "a.jpg")));
    }

    [Fact]
    public void RenameApplyMovesThePhotoWithItsSidecarMarkDescriptionAndLabels()
    {
        using var run = new CommandRun();
        string photo = run.File("a.jpg");
        run.File("a.jpg.xmp");
        run.Taken["a.jpg"] = new DateTime(2026, 6, 14, 15, 42, 7);
        run.Ok("mark", "set", "--path", photo, "--mark", "keep");
        run.Ok("props", "set-text", "--path", photo, "--property", "description", "--value", "sunrise");
        run.Ok("props", "add-label", "--path", photo, "--property", "tags", "--label", "Anna");

        string[] lines = run.Lines("rename", "apply", "--folder", run.Folder, "--confirm");

        Assert.Equal("""{"done":1,"total":1}""", lines[0]);
        string renamed = Path.Combine(run.Folder, "2026-06-14_154207_a.jpg");
        Assert.True(File.Exists(renamed));
        Assert.True(File.Exists(renamed + ".xmp"));
        Assert.False(File.Exists(photo));
        JsonElement file = JsonDocument.Parse(lines[^1]).RootElement.GetProperty("files").EnumerateArray().Single();
        Assert.Equal("renamed", file.GetProperty("status").GetString());

        JsonElement props = run.Ok("props", "get", "--path", renamed).GetProperty("properties");
        string? Text(string id) => props.EnumerateArray().Single(p => p.GetProperty("id").GetString() == id).ToString();
        Assert.Contains("sunrise", Text("description"));
        Assert.Contains("Anna", Text("tags"));
        Assert.Equal("keep", run.Ok("mark", "list", "--folder", run.Folder).GetProperty("files").EnumerateArray().Single().GetProperty("mark").GetString());
    }

    [Fact]
    public void SortWithoutConfirmSaysWhatWouldHappenAndMovesNothing()
    {
        using var run = new CommandRun();
        MarkedFolder(run);

        JsonElement said = run.Ok("sort", "--folder", run.Folder, "--apply-marks");

        Assert.False(said.GetProperty("applied").GetBoolean());
        Assert.Equal(2, said.GetProperty("count").GetInt32());
        Assert.Equal(1, said.GetProperty("keptUnchanged").GetInt32());
        Assert.Equal(2, said.GetProperty("unmarked").GetInt32());
        Assert.Empty(run.Bin.Sent);
        Assert.True(File.Exists(Path.Combine(run.Folder, "del1.jpg")));
    }

    [Fact]
    public void SortWithConfirmRecyclesTheDeleteMarkedFilesAndReportsEachOne()
    {
        using var run = new CommandRun();
        MarkedFolder(run);
        run.Bin.Refuse.Add("del2.jpg");
        foreach (string name in new[] { "del1.jpg", "del2.jpg" })
        {
            string path = Path.Combine(run.Folder, name);
            run.Ok("props", "set-text", "--path", path, "--property", "description", "--value", "sunrise");
            run.Ok("props", "add-label", "--path", path, "--property", "tags", "--label", "Anna");
        }

        string[] lines = run.Lines("sort", "--folder", run.Folder, "--apply-marks", "--confirm");

        bool HasAnna(string name) => new Deckle.Folders.ItemPropertyStore(run.DataRoot)
            .Read(Path.Combine(run.Folder, name)).Single().Properties.Any(v => v.Labels.Contains("Anna"));
        Assert.False(HasAnna("del1.jpg"));
        Assert.True(HasAnna("del2.jpg"));
        Assert.Equal("""{"done":1,"total":2}""", lines[0]);
        Assert.Equal(["del1.jpg", "del1.jpg.xmp"], run.Bin.Sent);
        Assert.False(File.Exists(Path.Combine(run.Folder, "del1.jpg")));
        Assert.True(File.Exists(Path.Combine(run.Folder, "del2.jpg")));
        Assert.True(File.Exists(Path.Combine(run.Folder, "keep.jpg")));
        Assert.True(File.Exists(Path.Combine(run.Folder, "plain.jpg")));
        JsonElement done = JsonDocument.Parse(lines[^1]).RootElement;
        Assert.Equal(1, done.GetProperty("recycled").GetInt32());
        JsonElement[] files = [.. done.GetProperty("files").EnumerateArray()];
        Assert.Equal(("del1.jpg", "recycled"), (files[0].GetProperty("name").GetString(), files[0].GetProperty("status").GetString()));
        Assert.Equal("refused", files[1].GetProperty("status").GetString());
        Assert.Contains("stays in its folder", files[1].GetProperty("reason").GetString());
    }

    [Fact]
    public void SortNeedsTheApplyMarksFlagAndAFlagTakesNoValue()
    {
        using var run = new CommandRun();

        Assert.Equal("The input --apply-marks is missing.", run.Fails("sort", "--folder", run.Folder).Reason);
        Assert.Equal("The input --confirm takes no value.", run.Fails("sort", "--folder", run.Folder, "--apply-marks", "--confirm=yes").Reason);
    }

    private static void MarkedFolder(CommandRun run)
    {
        run.File("del1.jpg");
        run.File("del1.jpg.xmp");
        run.File("del2.jpg");
        run.File("keep.jpg");
        run.File("plain.jpg");
        run.Ok("mark", "set", "--path", Path.Combine(run.Folder, "del1.jpg"), "--mark", "delete");
        run.Ok("mark", "set", "--path", Path.Combine(run.Folder, "del2.jpg"), "--mark", "delete");
        run.Ok("mark", "set", "--path", Path.Combine(run.Folder, "keep.jpg"), "--mark", "keep");
    }
}
