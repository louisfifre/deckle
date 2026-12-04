using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class BookmarksTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "deckle-browser-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void TheNewestBookmarkComesFirst()
    {
        var b = new Bookmarks();
        b.Add("https://a.test/", "A", T0, out bool addedA);
        b.Add("https://b.test/", "B", T0.AddMinutes(1), out bool addedB);

        Assert.True(addedA && addedB);
        Assert.Equal(["B", "A"], b.Items.Select(x => x.Title));
    }

    [Fact]
    public void AnAddressAlreadyKeptIsNotAddedTwiceItsTitleIsUpdatedAndItMovesToTheTop()
    {
        var b = new Bookmarks();
        b.Add("https://a.test/", "A", T0, out _);
        b.Add("https://b.test/", "B", T0, out _);
        Bookmark? again = b.Add("https://a.test/", "A2", T0.AddHours(1), out bool added);

        Assert.False(added);
        Assert.Equal(2, b.Count);
        Assert.Equal("A2", b.Items[0].Title);
        Assert.Equal(again, b.Items[0]);
        Assert.Equal(T0, b.Items[0].AddedAt);
    }

    [Fact]
    public void ABlankTitleOnARepeatKeepsTheKnownOne()
    {
        var b = new Bookmarks();
        b.Add("https://a.test/", "A", T0, out _);
        b.Add("https://a.test/", " ", T0, out _);

        Assert.Equal("A", b.Items[0].Title);
    }

    [Theory]
    [InlineData("about:blank")]
    [InlineData("file:///folder/x.html")]
    [InlineData("")]
    public void OnlyHttpAndHttpsPagesAreKept(string url)
    {
        var b = new Bookmarks();

        Assert.Null(b.Add(url, "T", T0, out bool added));
        Assert.False(added);
        Assert.Equal(0, b.Count);
    }

    [Fact]
    public void RenameChangesTheNameAndRefusesABlankOne()
    {
        var b = new Bookmarks();
        b.Add("https://a.test/", "A", T0, out _);

        Assert.True(b.Rename("https://a.test/", "  Mine "));
        Assert.Equal("Mine", b.Items[0].Title);
        Assert.False(b.Rename("https://a.test/", ""));
        Assert.False(b.Rename("https://a.test/", "   "));
        Assert.Equal("Mine", b.Items[0].Title);
        Assert.False(b.Rename("https://other.test/", "X"));
    }

    [Fact]
    public void RemoveDropsTheBookmarkAndTellsWhenThereWasNone()
    {
        var b = new Bookmarks();
        b.Add("https://a.test/", "A", T0, out _);

        Assert.True(b.Remove("https://a.test/"));
        Assert.False(b.Remove("https://a.test/"));
        Assert.Equal(0, b.Count);
        Assert.False(b.Contains("https://a.test/"));
    }

    [Fact]
    public void ChangesRaiseChangedAndRefusalsDoNot()
    {
        var b = new Bookmarks();
        int raised = 0;
        b.Changed += (_, _) => raised++;

        b.Add("https://a.test/", "A", T0, out _);
        b.Rename("https://a.test/", "B");
        b.Rename("https://a.test/", "");
        b.Remove("https://a.test/");
        b.Remove("https://a.test/");

        Assert.Equal(3, raised);
    }

    [Fact]
    public void SavedBookmarksComeBackInTheSameOrder()
    {
        string path = Path.Combine(_folder, "bookmarks.json");
        var b = new Bookmarks();
        b.Add("https://a.test/", "A", T0, out _);
        b.Add("https://b.test/", "B", T0.AddMinutes(1), out _);
        BookmarkStore.Save(b, path);

        Bookmarks loaded = BookmarkStore.Load(path, out string? reason);

        Assert.Null(reason);
        Assert.Equal(b.Items, loaded.Items);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void AMissingFileIsAnEmptyListWithoutReason()
    {
        Bookmarks loaded = BookmarkStore.Load(Path.Combine(_folder, "none.json"), out string? reason);

        Assert.Equal(0, loaded.Count);
        Assert.Null(reason);
    }

    [Fact]
    public void ADamagedFileIsAnEmptyListWithAReasonThatHoldsNoAddress()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "bookmarks.json");
        File.WriteAllText(path, "[{\"Url\":\"https://secret.test/\", broken");

        Bookmarks loaded = BookmarkStore.Load(path, out string? reason);

        Assert.Equal(0, loaded.Count);
        Assert.NotNull(reason);
        Assert.DoesNotContain("secret", reason);
    }
}
