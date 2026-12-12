using Xunit;
using System.Text.Json;

namespace Deckle.Folders.Cli.Tests;

// list, sizes, map and rename pattern: what the screen does of a folder, through
// the handler, on a temporary data root.
[Trait("Category", "integration")]
public sealed class FolderJobsCommandTests
{
    static string[] Names(JsonElement array, string property = "name") =>
        [.. array.EnumerateArray().Select(e => e.GetProperty(property).GetString()!)];

    [Fact]
    public void ListGivesFoldersThenFilesWithEveryPropertyTheScreenOffers()
    {
        using var run = new CommandRun();
        string a = run.File("b.txt", "12345");
        run.File("a.md");
        Directory.CreateDirectory(Path.Combine(run.Folder, "sub"));
        run.Ok("mark", "set", "--path", a, "--mark", "keep");
        run.Ok("props", "add-label", "--path", a, "--property", "tags", "--label", "x");
        run.Ok("props", "set-text", "--path", a, "--property", "description", "--value", "hello");
        string seen = run.Ok("props", "create", "--name", "Seen").GetProperty("property").GetProperty("id").GetString()!;
        run.Ok("props", "add-label", "--path", a, "--property", "Seen", "--label", "yes");

        JsonElement root = run.Ok("list", "--folder", run.Folder);

        Assert.Equal(3, root.GetProperty("count").GetInt32());
        JsonElement items = root.GetProperty("items");
        Assert.Equal(["sub", "a.md", "b.txt"], Names(items));
        Assert.Equal("folder", items[0].GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("properties").GetProperty("size").ValueKind);
        JsonElement b = items[2].GetProperty("properties");
        Assert.Equal(5, b.GetProperty("size").GetInt64());
        Assert.Equal("txt", b.GetProperty("type").GetString());
        Assert.Equal("keep", b.GetProperty("mark").GetString());
        Assert.Equal(["x"], b.GetProperty("tags").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("hello", b.GetProperty("description").GetString());
        Assert.Equal("yes", b.GetProperty(seen).EnumerateArray().Single().GetString());
        Assert.Equal("", items[1].GetProperty("properties").GetProperty("mark").GetString());
    }

    [Fact]
    public void ListGivesOnlyTheNamedPropertiesAndRefusesUnknownOnes()
    {
        using var run = new CommandRun();
        run.File("a.txt");

        JsonElement root = run.Ok("list", "--folder", run.Folder, "--properties", "size, Date,size");

        Assert.Equal(["size", "modified"], root.GetProperty("properties").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(["size", "modified"], root.GetProperty("items")[0].GetProperty("properties").EnumerateObject().Select(p => p.Name));
        Assert.Equal("The property is not known.", run.Fails("list", "--folder", run.Folder, "--properties", "nope").Error);
        Assert.Equal("The path is not a folder.", run.Fails("list", "--folder", run.File("a.txt")).Error);
    }

    [Fact]
    public void SizesGivesTotalSharesAndTheHeaviestFilesWithTheirFolder()
    {
        using var run = new CommandRun();
        run.File("loose.bin", new string('x', 100));
        string big = Path.Combine(Directory.CreateDirectory(Path.Combine(run.Folder, "big")).FullName, "huge.bin");
        File.WriteAllText(big, new string('x', 300));
        string small = Path.Combine(Directory.CreateDirectory(Path.Combine(run.Folder, "small")).FullName, "tiny.bin");
        File.WriteAllText(small, new string('x', 100));

        JsonElement root = run.Ok("sizes", "--folder", run.Folder, "--top", "1");

        Assert.Equal("completed", root.GetProperty("state").GetString());
        Assert.Equal(500, root.GetProperty("totalBytes").GetInt64());
        Assert.Equal(100, root.GetProperty("looseFiles").GetProperty("bytes").GetInt64());
        JsonElement folders = root.GetProperty("folders");
        Assert.Equal(["big", "small"], Names(folders));
        Assert.Equal(300, folders[0].GetProperty("bytes").GetInt64());
        Assert.Equal(0.6, folders[0].GetProperty("share").GetDouble(), 3);
        JsonElement heaviest = root.GetProperty("heaviest");
        Assert.Equal(["huge.bin"], Names(heaviest));
        Assert.Equal("big", heaviest[0].GetProperty("folder").GetString());
    }

    [Fact]
    public void SizesStoppedByCtrlCPrintsWhatItHasAsCancelled()
    {
        using var run = new CommandRun();
        run.File("a.bin");
        run.Stop.Cancel();

        (int exit, string text) = run.Call("sizes", "--folder", run.Folder);

        Assert.Equal(0, exit);
        Assert.Equal("cancelled", JsonDocument.Parse(text).RootElement.GetProperty("state").GetString());
    }

    [Fact]
    public void SizesRefusesABadTopAndAMissingFolder()
    {
        using var run = new CommandRun();

        Assert.Contains("whole number", run.Fails("sizes", "--folder", run.Folder, "--top", "many").Reason);
        Assert.Equal("The path is not a folder.", run.Fails("sizes", "--folder", Path.Combine(run.Root, "gone")).Error);
    }

    [Fact]
    public void MapListsTheFilesAnAgentReadsWithKindWeightAndLinks()
    {
        using var run = new CommandRun();
        run.File("AGENTS.md", "# Rules\nRun [the script](build.ps1).\n");
        run.File("build.ps1", "Write-Host hi\n");
        run.File("notes.txt");

        JsonElement root = run.Ok("map", "--folder", run.Folder);

        JsonElement items = root.GetProperty("items");
        JsonElement agents = items.EnumerateArray().Single(i => i.GetProperty("name").GetString() == "AGENTS.md");
        Assert.Equal("contextFile", agents.GetProperty("kind").GetString());
        Assert.Equal("Context file", agents.GetProperty("kindName").GetString());
        Assert.Equal("always", agents.GetProperty("read").GetString());
        Assert.True(agents.GetProperty("tokens").GetInt32() > 0);
        Assert.Equal(2, agents.GetProperty("lines").GetInt32());
        Assert.Equal(1, agents.GetProperty("links").GetInt32());
        JsonElement script = items.EnumerateArray().Single(i => i.GetProperty("name").GetString() == "build.ps1");
        Assert.Equal("script", script.GetProperty("kind").GetString());
        Assert.Equal("never", script.GetProperty("read").GetString());
        Assert.DoesNotContain("notes.txt", Names(items));
        Assert.Equal(1, root.GetProperty("links").GetArrayLength());
        Assert.True(root.GetProperty("alwaysReadTokens").GetInt32() > 0);
    }

    [Fact]
    public void MapOfAnEmptyFolderSaysSoAndStoppedKeepsWhatWasFound()
    {
        using var run = new CommandRun();
        run.File("notes.txt");

        Assert.True(run.Ok("map", "--folder", run.Folder).GetProperty("empty").GetBoolean());

        run.File("AGENTS.md", "# x");
        run.Stop.Cancel();
        (int exit, string text) = run.Call("map", "--folder", run.Folder);
        Assert.Equal(0, exit);
        Assert.True(JsonDocument.Parse(text).RootElement.GetProperty("stopped").GetBoolean());
        Assert.Equal("The path is not a folder.", run.Fails("map", "--folder", run.File("a.txt")).Error);
    }

    [Fact]
    public void RenamePatternPlansFirstThenAppliesOnTheSecondCall()
    {
        using var run = new CommandRun();
        run.File("b.jpg");
        run.File("a.jpg");
        run.Taken["a.jpg"] = new DateTime(2026, 6, 14, 15, 42, 7);
        File.SetLastWriteTime(Path.Combine(run.Folder, "b.jpg"), new DateTime(2025, 1, 2));
        string[] call = ["rename", "pattern", "--folder", run.Folder, "--files", "a.jpg,b.jpg",
                         "--pattern", "{date}_{n}_{name}", "--start", "7", "--digits", "3"];

        JsonElement plan = run.Ok(call);

        Assert.False(plan.GetProperty("applied").GetBoolean());
        Assert.Equal(["2026-06-14_007_a.jpg", "2025-01-02_008_b.jpg"], Names(plan.GetProperty("renames"), "newName"));
        Assert.True(File.Exists(Path.Combine(run.Folder, "a.jpg")));

        JsonElement applied = run.Ok([.. call, "--confirm"]);

        Assert.True(applied.GetProperty("applied").GetBoolean());
        Assert.Equal(2, applied.GetProperty("renamed").GetInt32());
        Assert.True(File.Exists(Path.Combine(run.Folder, "2026-06-14_007_a.jpg")));
        Assert.True(File.Exists(Path.Combine(run.Folder, "2025-01-02_008_b.jpg")));
        Assert.False(File.Exists(Path.Combine(run.Folder, "a.jpg")));
    }

    [Fact]
    public void RenamePatternKeepsTheMarkDescriptionLabelsAndSidecarsWithTheFile()
    {
        using var run = new CommandRun();
        string photo = run.File("a.jpg");
        run.File("a.jpg.xmp");
        run.Ok("mark", "set", "--path", photo, "--mark", "delete");
        run.Ok("props", "set-text", "--path", photo, "--property", "description", "--value", "sunset");
        run.Ok("props", "add-label", "--path", photo, "--property", "tags", "--label", "sea");

        run.Ok("rename", "pattern", "--folder", run.Folder, "--files", "a.jpg", "--pattern", "trip-{n}", "--confirm");

        string renamed = Path.Combine(run.Folder, "trip-1.jpg");
        Assert.True(File.Exists(renamed));
        Assert.True(File.Exists(renamed + ".xmp"));
        JsonElement properties = run.Ok("props", "get", "--path", renamed).GetProperty("properties");
        Assert.Equal("sunset", properties.EnumerateArray().Single(p => p.GetProperty("id").GetString() == "description").GetProperty("text").GetString());
        Assert.Equal(["sea"], properties.EnumerateArray().Single(p => p.GetProperty("id").GetString() == "tags").GetProperty("labels")
            .EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("delete", run.Ok("mark", "list", "--folder", run.Folder).GetProperty("files")[0].GetProperty("mark").GetString());
    }

    [Fact]
    public void RenamePatternUsesTheExtensionToken()
    {
        using var run = new CommandRun();
        run.File("Report.TXT");

        JsonElement plan = run.Ok("rename", "pattern", "--folder", run.Folder, "--files", "Report.TXT", "--pattern", "{name}-final.{ext}");

        Assert.Equal(["Report-final.TXT"], Names(plan.GetProperty("renames"), "newName"));
    }

    [Fact]
    public void RenamePatternGivingTheSameNameIsSkippedAndATakenNameGetsACounter()
    {
        using var run = new CommandRun();
        run.File("a.txt");
        run.File("b.txt");
        run.File("x.txt");

        JsonElement same = run.Ok("rename", "pattern", "--folder", run.Folder, "--files", "a.txt", "--pattern", "{name}");
        JsonElement clash = run.Ok("rename", "pattern", "--folder", run.Folder, "--files", "a.txt,b.txt", "--pattern", "x");

        Assert.Empty(same.GetProperty("renames").EnumerateArray());
        Assert.Equal(["a.txt"], Names(same.GetProperty("skipped"), "name"));
        Assert.Equal(["x-2.txt", "x-3.txt"], Names(clash.GetProperty("renames"), "newName"));
    }

    [Fact]
    public void RenamePatternRefusesBadPatternsNumbersAndFilesInWords()
    {
        using var run = new CommandRun();
        run.File("a.txt");
        string[] basis = ["rename", "pattern", "--folder", run.Folder, "--files", "a.txt"];

        Assert.Contains("{size} is not a token", run.Fails([.. basis, "--pattern", "{size}"]).Reason);
        Assert.Contains("brace", run.Fails([.. basis, "--pattern", "{name"]).Reason);
        Assert.Contains("not a name a file can have", run.Fails([.. basis, "--pattern", "a/b"]).Reason);
        Assert.Equal("The pattern is empty.", run.Fails([.. basis, "--pattern", " "]).Reason);
        Assert.Contains("whole number from 1 to 9", run.Fails([.. basis, "--pattern", "{n}", "--digits", "0"]).Reason);
        Assert.Contains("is not a file of", run.Fails("rename", "pattern", "--folder", run.Folder, "--files", "nope.txt", "--pattern", "x").Reason);
        Assert.Equal("The input --pattern is missing.", run.Fails(basis).Reason);
    }
}
