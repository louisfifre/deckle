using System.Collections.Concurrent;
using System.Text.Json;
using Xunit;

namespace Deckle.Core.Tests;

public sealed class JsonSettingsStoreTests
{
    public sealed class Sample
    {
        public int Value { get; set; }
    }

    private static JsonSerializerOptions Options() => new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private static readonly TimeSpan FollowTimeout = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan QuietWindow =
        JsonSettingsStore<Sample>.ExternalWriteSettle * 4;

    private sealed class TempStore : IDisposable
    {
        private readonly string _folder = Path.Combine(
            Path.GetTempPath(), $"deckle-core-test-{Guid.NewGuid():N}");

        public string FilePath => Path.Combine(_folder, "settings.json");
        public JsonSettingsStore<Sample> Store { get; }
        public ManualResetEventSlim Changed { get; } = new();
        public ConcurrentQueue<string> Warnings { get; } = new();

        public TempStore(string? initialText = null)
        {
            Directory.CreateDirectory(_folder);
            if (initialText is not null) File.WriteAllText(FilePath, initialText);
            Store = new JsonSettingsStore<Sample>(
                FilePath, $"Deckle-Core-Test-{Guid.NewGuid():N}", Options(),
                logWarning: Warnings.Enqueue);
            Store.Changed += () => Changed.Set();
        }

        public void Dispose()
        {
            Store.Dispose();
            Changed.Dispose();
            try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    [Trait("Category", "integration")]
    public void AWriteFromOutsideReplacesCurrentAndRaisesChanged()
    {
        using var temp = new TempStore();

        File.WriteAllText(temp.FilePath, "{ \"value\": 7 }");

        Assert.True(
            temp.Changed.Wait(FollowTimeout, TestContext.Current.CancellationToken),
            "Changed was not raised after an external write");
        Assert.Equal(7, temp.Store.Current.Value);
    }

    [Fact]
    [Trait("Category", "integration")]
    public void ItsOwnWriteKeepsTheInMemoryInstance()
    {
        using var temp = new TempStore();
        var before = temp.Store.Current;
        before.Value = 3;

        temp.Store.Flush();
        Thread.Sleep(QuietWindow);

        Assert.Same(before, temp.Store.Current);
        Assert.Equal(3, temp.Store.Current.Value);
    }

    [Fact]
    [Trait("Category", "integration")]
    public void AHalfWrittenFileIsIgnoredUntilAValidOneLands()
    {
        using var temp = new TempStore();
        var before = temp.Store.Current;

        File.WriteAllText(temp.FilePath, "{ \"value\": ");
        Thread.Sleep(QuietWindow);

        Assert.False(temp.Changed.IsSet, "Changed was raised on an invalid file");
        Assert.Same(before, temp.Store.Current);

        File.WriteAllText(temp.FilePath, "{ \"value\": 9 }");

        Assert.True(
            temp.Changed.Wait(FollowTimeout, TestContext.Current.CancellationToken),
            "Changed was not raised once the file became valid");
        Assert.Equal(9, temp.Store.Current.Value);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AnUnreadableFileKeepsItsTextInABackupBeforeDefaultsOverwriteIt()
    {
        const string damaged = "{ not json";
        using var temp = new TempStore(damaged);

        Assert.Equal(0, temp.Store.Current.Value);
        temp.Store.Flush();

        Assert.Equal(damaged, File.ReadAllText(
            temp.FilePath + JsonSettingsStore<Sample>.BackupExtension));
        Assert.Equal(0, JsonSerializer.Deserialize<Sample>(
            File.ReadAllText(temp.FilePath), Options())!.Value);
        Assert.Contains(temp.Warnings, w => w.Contains("reason=parse_failed"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AReadableFileLeavesNoBackup()
    {
        using var temp = new TempStore("{ \"value\": 2 }");

        temp.Store.Flush();

        Assert.False(File.Exists(
            temp.FilePath + JsonSettingsStore<Sample>.BackupExtension));
        Assert.Equal(2, temp.Store.Current.Value);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void DisposingTheStoreWritesAPendingDebouncedSave()
    {
        using var temp = new TempStore();

        temp.Store.Replace(new Sample { Value = 42 });
        temp.Store.Dispose();

        Assert.Equal(42, JsonSerializer.Deserialize<Sample>(
            File.ReadAllText(temp.FilePath), Options())!.Value);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void ASaveAfterDisposeIsStillWritten()
    {
        using var temp = new TempStore();
        temp.Store.Dispose();

        temp.Store.Replace(new Sample { Value = 8 });

        Assert.Equal(8, JsonSerializer.Deserialize<Sample>(
            File.ReadAllText(temp.FilePath), Options())!.Value);
    }

    [Fact]
    [Trait("Category", "integration")]
    public void DisposingWithNothingPendingLeavesTheFileAlone()
    {
        using var temp = new TempStore("{ \"value\": 5 }");
        string before = File.ReadAllText(temp.FilePath);

        temp.Store.Dispose();
        temp.Store.Dispose();

        Assert.Equal(before, File.ReadAllText(temp.FilePath));
    }

    [Fact]
    [Trait("Category", "integration")]
    [Trait("Category", "regression")]
    public void AThrowingChangedHandlerDoesNotStopTheStoreFollowing()
    {
        using var temp = new TempStore();
        int calls = 0;
        temp.Store.Changed += () =>
        {
            if (Interlocked.Increment(ref calls) == 1)
                throw new InvalidOperationException("subscriber failure");
        };

        File.WriteAllText(temp.FilePath, "{ \"value\": 4 }");
        Assert.True(
            temp.Changed.Wait(FollowTimeout, TestContext.Current.CancellationToken),
            "Changed was not raised after the first external write");
        Assert.Equal(4, temp.Store.Current.Value);

        temp.Changed.Reset();
        File.WriteAllText(temp.FilePath, "{ \"value\": 5 }");

        Assert.True(
            temp.Changed.Wait(FollowTimeout, TestContext.Current.CancellationToken),
            "Changed was not raised after a subscriber threw");
        Assert.Equal(5, temp.Store.Current.Value);
    }
}
