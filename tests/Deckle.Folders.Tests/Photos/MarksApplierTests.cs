using Xunit;

namespace Deckle.Folders.Tests;

// The marks are applied in one step, after a summary: the photos to delete go
// to the Recycle Bin, kept and unmarked photos do not change (12.6, 12.22).
// The bin is the IRecycleBin seam, played here by a stand-in that moves files
// aside, so the step is exercised without the shell.
[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class MarksApplierTests
{
    [Fact]
    public void ThePlanIsTheSummaryTheDialogShows()
    {
        using var scratch = new ScratchFolder();
        (string shoot, FileMarkStore marks) = Shoot(scratch);

        MarksPlan plan = MarksApplier.Plan(shoot, PhotoFolder.List(shoot).Photos, marks);

        Assert.Equal(["b.NEF", "c.NEF"], plan.Recycles.Select(r => r.Photo.Name));
        Assert.Equal(2000 + 3000, plan.RecycleBytes);
        Assert.Equal(1, plan.KeptUnchanged);
        Assert.Equal(1, plan.Unmarked);
        Assert.False(plan.IsEmpty);
    }

    [Fact]
    public void ApplyingRecyclesTheDeletedPhotosWithTheirSidecarsAndNothingElse()
    {
        using var scratch = new ScratchFolder();
        (string shoot, FileMarkStore marks) = Shoot(scratch);
        scratch.File("xmp", "Shoot", "b.NEF.xmp");
        var bin = new AsideBin(scratch.Folder("bin"));
        var progress = new List<int>();

        MarksOutcome outcome = MarksApplier.Execute(MarksApplier.Plan(shoot, PhotoFolder.List(shoot).Photos, marks), marks, bin, new SyncProgress(progress));

        Assert.Equal(2, outcome.Recycled);
        Assert.Empty(outcome.NotApplied);
        Assert.Equal(["a.NEF", "d.NEF"], Directory.GetFiles(shoot).Select(Path.GetFileName).Order());
        Assert.Equal(["b.NEF", "b.NEF.xmp", "c.NEF"], Directory.GetFiles(bin.Folder).Select(Path.GetFileName).Order());
        Assert.Equal([1, 2], progress);
    }

    [Fact]
    public void AfterApplyingTheKeptMarksStayAndTheDeletedOnesLeave()
    {
        using var scratch = new ScratchFolder();
        (string shoot, FileMarkStore marks) = Shoot(scratch);

        MarksApplier.Execute(MarksApplier.Plan(shoot, PhotoFolder.List(shoot).Photos, marks), marks, new AsideBin(scratch.Folder("bin")));

        Assert.Equal(new MarkCounts(Unmarked: 1, Keep: 1, Delete: 0), marks.Count(PhotoFolder.List(shoot).Photos));
        Assert.True(MarksApplier.Plan(shoot, PhotoFolder.List(shoot).Photos, marks).IsEmpty);
    }

    [Fact]
    public void ApplyingMarks_RemovesTheDescriptionAndPropertiesOfARecycledFile_AndKeepsThoseOfAKeptFile()
    {
        using var scratch = new ScratchFolder();
        (string shoot, FileMarkStore marks) = Shoot(scratch);
        string data = scratch.Folder("data");
        var descriptions = new ItemDescriptionStore(data, shoot);
        var properties = new ItemPropertyStore(data);
        var writtenAt = new DateTimeOffset(2026, 11, 15, 10, 0, 0, TimeSpan.Zero);
        foreach (string name in new[] { "a.NEF", "b.NEF" })
        {
            descriptions.Set(name, new PhotoDescription("Un chat.", "model", writtenAt));
            properties.AddLabel(Path.Combine(shoot, name), ItemProperty.TagsId, "sample");
        }

        MarksApplier.Execute(MarksApplier.Plan(shoot, PhotoFolder.List(shoot).Photos, marks), marks,
            new AsideBin(scratch.Folder("bin")), descriptions: descriptions, properties: properties);

        var descriptionsAgain = new ItemDescriptionStore(data, shoot);
        var propertiesAgain = new ItemPropertyStore(data);
        Assert.False(descriptionsAgain.IsDescribed("b.NEF"));
        Assert.True(descriptionsAgain.IsDescribed("a.NEF"));
        Assert.DoesNotContain(propertiesAgain.Read(Path.Combine(shoot, "b.NEF")).Single().Properties, v => v.Labels.Contains("sample"));
        Assert.Equal(["sample"], propertiesAgain.Read(Path.Combine(shoot, "a.NEF")).Single().Properties.Single(v => v.Property.Id == ItemProperty.TagsId).Labels);
    }

    [Fact]
    public void APhotoTheBinRefusesStaysWithItsMarkAndIsNamed()
    {
        using var scratch = new ScratchFolder();
        (string shoot, FileMarkStore marks) = Shoot(scratch);
        var bin = new AsideBin(scratch.Folder("bin")) { Refuse = "c.NEF" };

        MarksOutcome outcome = MarksApplier.Execute(MarksApplier.Plan(shoot, PhotoFolder.List(shoot).Photos, marks), marks, bin);

        Assert.Equal("c.NEF", Assert.Single(outcome.NotApplied).Name);
        Assert.True(File.Exists(Path.Combine(shoot, "c.NEF")));
        Assert.Equal(FileMark.Delete, marks.MarkOf("c.NEF"));
    }

    [Fact]
    public void AfterStopTheUnfinishedPhotosStayWithTheirMarksAndAreNamed()
    {
        using var scratch = new ScratchFolder();
        (string shoot, FileMarkStore marks) = Shoot(scratch);
        using var cancel = new CancellationTokenSource();
        var bin = new AsideBin(scratch.Folder("bin")) { CancelAfterFirst = cancel };

        MarksOutcome outcome = MarksApplier.Execute(MarksApplier.Plan(shoot, PhotoFolder.List(shoot).Photos, marks), marks, bin, cancel: cancel.Token);

        Assert.Equal(["b.NEF"], outcome.Recycles.Where(r => r.Outcome.Status == RecycleStatus.Recycled).Select(r => r.Photo.Name));
        Assert.Equal(RecycleStatus.NotDone, outcome.Recycles.Single(r => r.Photo.Name == "c.NEF").Outcome.Status);
        Assert.Equal("c.NEF", Assert.Single(outcome.NotApplied).Name);
        Assert.True(File.Exists(Path.Combine(shoot, "c.NEF")));
        Assert.Equal(FileMark.Delete, marks.MarkOf("c.NEF"));
    }

    [Fact]
    public void TheApplierWorksOnFilesOfAnyTypeAndSumsTheirSizes()
    {
        using var scratch = new ScratchFolder();
        string docs = scratch.Folder("Docs");
        File.WriteAllBytes(Path.Combine(docs, "notes.md"), new byte[300]);
        File.WriteAllBytes(Path.Combine(docs, "scan.pdf"), new byte[700]);
        File.WriteAllBytes(Path.Combine(docs, "keep.txt"), new byte[10]);
        var marks = new FileMarkStore(scratch.Folder("data"), docs);
        marks.Mark(["notes.md", "scan.pdf"], FileMark.Delete);
        marks.Mark("keep.txt", FileMark.Keep);
        PhotoFile[] files = [.. Directory.GetFiles(docs).Select(f => new PhotoFile(Path.GetFileName(f), f, new FileInfo(f).Length, File.GetLastWriteTimeUtc(f)))];

        MarksPlan plan = MarksApplier.Plan(docs, files, marks);

        Assert.Equal(2, plan.Recycles.Count);
        Assert.Equal(1000, plan.RecycleBytes);
        Assert.Equal(1, plan.KeptUnchanged);
        MarksOutcome outcome = MarksApplier.Execute(plan, marks, new AsideBin(scratch.Folder("bin")));
        Assert.Equal(2, outcome.Recycled);
        Assert.Empty(outcome.Failures);
        Assert.Equal(["keep.txt"], Directory.GetFiles(docs).Select(Path.GetFileName));
    }

    [Fact]
    public void FilesOfTwoFoldersMakeOnePlanAndEachFolderKeepsItsOwnMarks()
    {
        using var scratch = new ScratchFolder();
        string one = scratch.Folder("One");
        string two = scratch.Folder("Two");
        File.WriteAllBytes(Path.Combine(one, "a.txt"), new byte[100]);
        File.WriteAllBytes(Path.Combine(one, "k.txt"), new byte[5]);
        File.WriteAllBytes(Path.Combine(two, "b.txt"), new byte[200]);
        File.WriteAllBytes(Path.Combine(two, "c.txt"), new byte[400]);
        var stores = new Dictionary<string, FileMarkStore>
        {
            [one] = new FileMarkStore(scratch.Folder("data1"), one),
            [two] = new FileMarkStore(scratch.Folder("data2"), two),
        };
        stores[one].Mark("a.txt", FileMark.Delete);
        stores[one].Mark("k.txt", FileMark.Keep);
        stores[two].Mark(["b.txt", "c.txt"], FileMark.Delete);
        PhotoFile[] files = [.. new[] { one, two }.SelectMany(Directory.GetFiles)
            .Select(f => new PhotoFile(Path.GetFileName(f), f, new FileInfo(f).Length, File.GetLastWriteTimeUtc(f)))];

        MarksPlan plan = MarksApplier.Plan(files, folder => stores[folder]);

        Assert.Equal(3, plan.Recycles.Count);
        Assert.Equal(700, plan.RecycleBytes);
        Assert.Equal(1, plan.KeptUnchanged);
        var bin = new AsideBin(scratch.Folder("bin")) { Refuse = "c.txt" };
        MarksOutcome outcome = MarksApplier.Execute(plan, folder => stores[folder], bin);

        Assert.Equal(2, outcome.Recycled);
        Assert.Equal("c.txt", Assert.Single(outcome.NotApplied).Name);
        Assert.True(File.Exists(Path.Combine(two, "c.txt")));
        Assert.Equal(FileMark.None, stores[one].MarkOf("a.txt"));
        Assert.Equal(FileMark.Keep, stores[one].MarkOf("k.txt"));
        Assert.Equal(FileMark.None, stores[two].MarkOf("b.txt"));
        Assert.Equal(FileMark.Delete, stores[two].MarkOf("c.txt"));
    }

    [Theory]
    [InlineData(unchecked((int)0x80070020), ApplyFailureReason.InUse)]
    [InlineData(unchecked((int)0x80070021), ApplyFailureReason.InUse)]
    [InlineData(unchecked((int)0x80070005), ApplyFailureReason.AccessDenied)]
    [InlineData(unchecked((int)0x80070002), ApplyFailureReason.NoLongerThere)]
    [InlineData(unchecked((int)0x80070003), ApplyFailureReason.NoLongerThere)]
    [InlineData(unchecked((int)0x80004005), ApplyFailureReason.Other)]
    [InlineData(0, ApplyFailureReason.Other)]
    public void AFailureIsNamedByItsReasonFromTheErrorTheShellGave(int hresult, ApplyFailureReason reason)
    {
        using var scratch = new ScratchFolder();
        (string shoot, FileMarkStore marks) = Shoot(scratch);
        var bin = new AsideBin(scratch.Folder("bin")) { Refuse = "c.NEF", RefuseWith = hresult };

        MarksOutcome outcome = MarksApplier.Execute(MarksApplier.Plan(shoot, PhotoFolder.List(shoot).Photos, marks), marks, bin);

        ApplyFailure failure = Assert.Single(outcome.Failures);
        Assert.Equal("c.NEF", failure.Name);
        Assert.Equal(reason, failure.Reason);
        Assert.Equal("Apply_Reason_" + reason, failure.ResourceKey);
        Assert.Equal(FileMark.Delete, marks.MarkOf("c.NEF"));
    }

    [Fact]
    public void AFileGoneBeforeItsTurnAndAStoppedFileAreFailuresWithTheirOwnReason()
    {
        using var scratch = new ScratchFolder();
        (string shoot, FileMarkStore marks) = Shoot(scratch);
        MarksPlan plan = MarksApplier.Plan(shoot, PhotoFolder.List(shoot).Photos, marks);
        File.Delete(Path.Combine(shoot, "b.NEF"));
        using var cancel = new CancellationTokenSource();
        var bin = new AsideBin(scratch.Folder("bin")) { MissingWhenAbsent = true, CancelAfterFirst = cancel };

        MarksOutcome outcome = MarksApplier.Execute(plan, marks, bin, cancel: cancel.Token);

        Assert.Equal(
            [new ApplyFailure("b.NEF", ApplyFailureReason.NoLongerThere), new ApplyFailure("c.NEF", ApplyFailureReason.Stopped)],
            outcome.Failures);
    }

    // a kept, b and c to delete, d unmarked; sizes 1000 to 4000 bytes.
    private static (string Shoot, FileMarkStore Marks) Shoot(ScratchFolder scratch)
    {
        string shoot = scratch.Folder("Shoot");
        string[] names = ["a.NEF", "b.NEF", "c.NEF", "d.NEF"];
        for (int i = 0; i < names.Length; i++) File.WriteAllBytes(Path.Combine(shoot, names[i]), new byte[(i + 1) * 1000]);
        var marks = new FileMarkStore(scratch.Folder("data"), shoot);
        marks.Mark("a.NEF", FileMark.Keep);
        marks.Mark(["b.NEF", "c.NEF"], FileMark.Delete);
        return (shoot, marks);
    }

    private sealed class AsideBin(string folder) : IRecycleBin
    {
        public string Folder { get; } = folder;
        public string? Refuse { get; init; }

        // The error the shell gave for the refused file.
        public int RefuseWith { get; init; }

        // A file already gone comes back Missing, as the real bin says.
        public bool MissingWhenAbsent { get; init; }

        // Stop pressed once the first photo is done.
        public CancellationTokenSource? CancelAfterFirst { get; init; }

        public void Recycle(IReadOnlyList<string> paths, Action<int, RecycleOutcome> onEach, CancellationToken cancel)
        {
            for (int i = 0; i < paths.Count; i++)
            {
                if (i == 1) CancelAfterFirst?.Cancel();
                if (cancel.IsCancellationRequested)
                {
                    onEach(i, new RecycleOutcome(RecycleStatus.NotDone));
                    continue;
                }
                if (Path.GetFileName(paths[i]) == Refuse)
                {
                    onEach(i, new RecycleOutcome(RecycleStatus.Failed, RefuseWith));
                    continue;
                }
                if (MissingWhenAbsent && !File.Exists(paths[i]))
                {
                    onEach(i, new RecycleOutcome(RecycleStatus.Missing));
                    continue;
                }
                string to = Path.Combine(Folder, Path.GetFileName(paths[i]));
                File.Move(paths[i], to);
                onEach(i, new RecycleOutcome(RecycleStatus.Recycled, 0, to));
            }
        }
    }

    private sealed class SyncProgress(List<int> seen) : IProgress<int>
    {
        public void Report(int value) => seen.Add(value);
    }
}
