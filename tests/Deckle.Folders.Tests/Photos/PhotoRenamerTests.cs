using Xunit;

namespace Deckle.Folders.Tests;

// A renamed photo starts with the date it was taken, year then month then day.
[Trait("Category", "unit")]
public sealed class PhotoRenameRuleTests
{
    private static readonly DateTime Taken = new(2026, 6, 14, 15, 42, 7);

    [Fact]
    public void TheNameStartsWithTheDateAndTimeThenTheOriginalName() =>
        Assert.Equal("2026-06-14_154207_DSC_0217.NEF", PhotoRenameRule.NameFor("DSC_0217.NEF", Taken));

    [Fact]
    public void ANameAlreadyDatedIsNeverPrefixedTwice() =>
        Assert.Equal("2026-06-14_154207_DSC_0217.NEF", PhotoRenameRule.NameFor("2025-01-01_000000_DSC_0217.NEF", Taken));

    [Fact]
    public void NamesSortByTimeAcrossCameras()
    {
        string[] names =
        [
            PhotoRenameRule.NameFor("IMG_9001.HEIC", Taken.AddMinutes(1)),
            PhotoRenameRule.NameFor("DSC_0217.NEF", Taken),
            PhotoRenameRule.NameFor("IMG_8999.HEIC", Taken.AddDays(-1)),
        ];

        Assert.Equal(["IMG_8999", "DSC_0217", "IMG_9001"],
            names.Order(StringComparer.Ordinal).Select(n => Path.GetFileNameWithoutExtension(PhotoRenameRule.WithoutDatePrefix(n))));
    }

    [Fact]
    public void ACounterGoesBeforeTheExtension() =>
        Assert.Equal("2026-06-14_154207_DSC_0217-2.NEF", PhotoRenameRule.WithCounter("2026-06-14_154207_DSC_0217.NEF", 2));
}

[Collection(FoldersProviderCollection.Name)]
[Trait("Category", "integration")]
public sealed class PhotoRenamerTests
{
    private static readonly DateTime Taken = new(2026, 6, 14, 15, 42, 7);

    [Fact]
    public void APhotoAndItsDarktableSidecarsTakeTheDatedName()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        scratch.File("raw", "Shoot", "DSC_0217.NEF");
        scratch.File("xmp", "Shoot", "DSC_0217.NEF.xmp");
        scratch.File("xmp", "Shoot", "DSC_0217_01.NEF.xmp");
        scratch.File("other", "Shoot", "DSC_0217.xmp");

        RenamePlan plan = PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, _ => Taken);
        IReadOnlyList<RenameResult> results = PhotoRenamer.Execute(plan, marks: null);

        Assert.Equal(RenameStatus.Renamed, Assert.Single(results).Status);
        Assert.Equal(
            ["2026-06-14_154207_DSC_0217.NEF", "2026-06-14_154207_DSC_0217.NEF.xmp", "2026-06-14_154207_DSC_0217_01.NEF.xmp", "DSC_0217.xmp"],
            Directory.GetFiles(shoot).Select(Path.GetFileName).Order(StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void TwoPhotosOfTheSameNameAndSecondDoNotCollide()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "2026-06-14_154207_DSC_0217.NEF");
        scratch.File("x", "Shoot", "DSC_0217.NEF");

        RenamePlan plan = PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, _ => Taken);

        PlannedRename rename = Assert.Single(plan.Renames);
        Assert.Equal("2026-06-14_154207_DSC_0217-2.NEF", rename.NewName);
        Assert.Equal(RenameSkipReason.AlreadyNamed, Assert.Single(plan.Skipped).Reason);
    }

    [Fact]
    public void APhotoWithoutADateTakenKeepsItsName()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "scan.jpg");

        RenamePlan plan = PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, _ => null);

        Assert.Empty(plan.Renames);
        Assert.Equal(RenameSkipReason.NoDateTaken, Assert.Single(plan.Skipped).Reason);
    }

    [Fact]
    public void ADateReadFromTheFileNamesIt()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        new ExifSample().WriteJpeg(Path.Combine(shoot, "DSC_0217.JPG"));

        RenamePlan plan = PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, p => CaptureDataReader.Read(p.Path).Data.Taken);

        Assert.Equal("2026-06-14_154207_DSC_0217.JPG", Assert.Single(plan.Renames).NewName);
    }

    [Fact]
    public void ANameTakenSinceThePlanLeavesThePhotoAsItWas()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "DSC_0217.NEF");
        RenamePlan plan = PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, _ => Taken);
        scratch.File("other", "Shoot", "2026-06-14_154207_DSC_0217.NEF");

        RenameResult result = Assert.Single(PhotoRenamer.Execute(plan, marks: null));

        Assert.Equal(RenameStatus.TargetTaken, result.Status);
        Assert.True(File.Exists(Path.Combine(shoot, "DSC_0217.NEF")));
    }

    [Fact]
    public void AMarkFollowsItsPhotoToTheNewName()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "DSC_0217.NEF");
        var marks = new FileMarkStore(scratch.Folder("data"), shoot);
        marks.Mark("DSC_0217.NEF", FileMark.Keep);

        PhotoRenamer.Execute(PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, _ => Taken), marks);

        Assert.Equal(FileMark.Keep, marks.MarkOf("2026-06-14_154207_DSC_0217.NEF"));
        Assert.Equal(FileMark.None, marks.MarkOf("DSC_0217.NEF"));
    }

    [Fact]
    public void ThePlanListsOldAndNewNamesAndLeavesOutThePhotoWithoutADateWithItsReason()
    {
        using var scratch = new ScratchFolder();
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "DSC_0001.JPG");
        scratch.File("x", "Shoot", "DSC_0002.JPG");
        scratch.File("x", "Shoot", "scan.jpg");

        RenamePlan plan = PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos,
            p => p.Name == "scan.jpg" ? null : Taken.AddMinutes(p.Name == "DSC_0002.JPG" ? 1 : 0));

        Assert.Equal(
            [("DSC_0001.JPG", "2026-06-14_154207_DSC_0001.JPG"), ("DSC_0002.JPG", "2026-06-14_154307_DSC_0002.JPG")],
            plan.Renames.Select(r => (r.Photo.Name, r.NewName)));
        SkippedRename skipped = Assert.Single(plan.Skipped);
        Assert.Equal("scan.jpg", skipped.Photo.Name);
        Assert.Equal(RenameSkipReason.NoDateTaken, skipped.Reason);
        // Nothing changes before the plan is executed.
        Assert.Equal(["DSC_0001.JPG", "DSC_0002.JPG", "scan.jpg"], Directory.GetFiles(shoot).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void TheMarkAndTheDescriptionFollowThePhotoAndComeBackAfterARestart()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "DSC_0001.JPG");
        scratch.File("x", "Shoot", "DSC_0002.JPG");
        var marks = new FileMarkStore(data, shoot);
        marks.Mark("DSC_0001.JPG", FileMark.Delete);
        var descriptions = new ItemDescriptionStore(data, shoot);
        descriptions.Set("DSC_0001.JPG", new PhotoDescription("Un chat.", "model", new DateTimeOffset(2026, 11, 15, 10, 0, 0, TimeSpan.Zero)));

        PhotoRenamer.Execute(PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, _ => Taken), marks, descriptions);

        var marksAgain = new FileMarkStore(data, shoot);
        var descriptionsAgain = new ItemDescriptionStore(data, shoot);
        Assert.Equal(FileMark.Delete, marksAgain.MarkOf("2026-06-14_154207_DSC_0001.JPG"));
        Assert.Equal(FileMark.None, marksAgain.MarkOf("DSC_0001.JPG"));
        Assert.Equal("Un chat.", descriptionsAgain.DescriptionOf("2026-06-14_154207_DSC_0001.JPG")?.Text);
        Assert.False(descriptionsAgain.IsDescribed("DSC_0001.JPG"));
    }

    [Fact]
    public void APhotoThatCouldNotMoveKeepsItsMarkAndItsDescription()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        scratch.File("x", "Shoot", "DSC_0001.JPG");
        var marks = new FileMarkStore(data, shoot);
        marks.Mark("DSC_0001.JPG", FileMark.Keep);
        var descriptions = new ItemDescriptionStore(data, shoot);
        descriptions.Set("DSC_0001.JPG", new PhotoDescription("Un chat.", "model", new DateTimeOffset(2026, 11, 15, 10, 0, 0, TimeSpan.Zero)));
        RenamePlan plan = PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, _ => Taken);
        scratch.File("other", "Shoot", "2026-06-14_154207_DSC_0001.JPG");

        RenameResult result = Assert.Single(PhotoRenamer.Execute(plan, marks, descriptions));

        Assert.Equal(RenameStatus.TargetTaken, result.Status);
        Assert.Equal(FileMark.Keep, marks.MarkOf("DSC_0001.JPG"));
        Assert.True(descriptions.IsDescribed("DSC_0001.JPG"));
    }

    [Fact]
    public void ATagAndAUserPropertyFollowThePhotoAndComeBackAfterARestart()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        string photo = scratch.File("x", "Shoot", "DSC_0001.JPG");
        var properties = new ItemPropertyStore(data);
        ItemProperty seen = properties.Create("Seen", out _)!;
        properties.AddLabel(photo, ItemProperty.TagsId, "sample");
        properties.AddLabel(photo, seen.Id, "twice");

        PhotoRenamer.Execute(PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, _ => Taken), marks: null, properties: properties);

        string renamed = Path.Combine(shoot, "2026-06-14_154207_DSC_0001.JPG");
        var again = new ItemPropertyStore(data);
        Assert.Equal(["sample"], Labels(again, renamed, ItemProperty.TagsId));
        Assert.Equal(["twice"], Labels(again, renamed, seen.Id));
        Assert.Empty(Labels(again, photo, ItemProperty.TagsId));
    }

    [Fact]
    public void APhotoThatCouldNotMoveKeepsItsTag()
    {
        using var scratch = new ScratchFolder();
        string data = scratch.Folder("data");
        string shoot = scratch.Folder("Shoot");
        string photo = scratch.File("x", "Shoot", "DSC_0001.JPG");
        var properties = new ItemPropertyStore(data);
        properties.AddLabel(photo, ItemProperty.TagsId, "sample");
        RenamePlan plan = PhotoRenamer.Plan(shoot, PhotoFolder.List(shoot).Photos, _ => Taken);
        scratch.File("other", "Shoot", "2026-06-14_154207_DSC_0001.JPG");

        PhotoRenamer.Execute(plan, marks: null, properties: properties);

        Assert.Equal(["sample"], Labels(properties, photo, ItemProperty.TagsId));
    }

    private static IReadOnlyList<string> Labels(ItemPropertyStore store, string path, string propertyId) =>
        store.Read(path).Single().Properties.Single(v => v.Property.Id == propertyId).Labels;
}
