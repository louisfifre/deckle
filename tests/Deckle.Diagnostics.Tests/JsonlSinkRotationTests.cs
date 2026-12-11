using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.IO;
using Deckle.Diagnostics;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Diagnostics.Tests;

[Trait("Category", "integration")]
public sealed class JsonlSinkRotationTests
{
    private static JsonlSink NewSink(string active, int maxLines, int? maxArchives = null) =>
        new(
            filePath:  active,
            kindLabel: "log",
            predicate: _ => true,
            schema:    JsonlSchema.SelfDescribing,
            rotation:  new JsonlRotationPolicy(maxLines, maxArchives));

    private static EventEntry Line(int n) =>
        new(
            timestamp:        DateTimeOffset.Now,
            provider:         "Deckle-RotationTest",
            eventName:        "Line",
            level:            EventLevel.Informational,
            keywords:         EventKeywords.None,
            kind:             ObservationKind.Operational,
            formattedMessage: $"line | n={n}",
            payload:          new Dictionary<string, object?> { ["n"] = n });

    private static string NewTempDir(string tag)
    {
        string dir = Path.Combine(AppContext.BaseDirectory, $"jsonl-rotation-{tag}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string Generation(string dir, int n) =>
        Path.Combine(dir, "archive", $"trace.jsonl.{n:D4}");

    [Fact]
    public void ACapReadAtEachRollTrimsAtTheNextRollAfterItIsLowered()
    {
        string dir = NewTempDir("live-cap");
        string active = Path.Combine(dir, "trace.jsonl");
        int? cap = null;

        var sink = new JsonlSink(
            filePath:  active,
            kindLabel: "log",
            predicate: _ => true,
            schema:    JsonlSchema.SelfDescribing,
            rotation:  new JsonlRotationPolicy(1, () => cap));
        try
        {
            for (int i = 0; i < 5; i++) sink.Write(Line(i));
            sink.Flush();
            Assert.Equal(4, Directory.GetFiles(Path.Combine(dir, "archive")).Length);

            cap = 2;
            sink.Write(Line(5));
            sink.Flush();

            Assert.Equal(2, Directory.GetFiles(Path.Combine(dir, "archive")).Length);
            Assert.False(File.Exists(Generation(dir, 1)));
            Assert.True(File.Exists(Generation(dir, 5)));
        }
        finally
        {
            sink.Dispose();
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ACapReaderThatThrowsDeletesNoGeneration()
    {
        var policy = new JsonlRotationPolicy(10, () => throw new InvalidOperationException("unreadable"));
        Assert.Null(policy.MaxArchives);
    }

    [Fact]
    public void ACapBelowOneKeepsOneGeneration()
    {
        var policy = new JsonlRotationPolicy(10, () => 0);
        Assert.Equal(1, policy.MaxArchives);
    }

    [Fact]
    public void RollsByLineCountIntoArchiveSubfolderWithPaddedIndex()
    {
        string dir = NewTempDir("roll");
        string active = Path.Combine(dir, "trace.jsonl");

        var sink = NewSink(active, maxLines: 3);
        try
        {
            for (int i = 0; i < 4; i++) sink.Write(Line(i));
            sink.Flush();

            Assert.True(File.Exists(active));
            Assert.Single(SharedFileReader.ReadAllLines(active));
            Assert.True(File.Exists(Generation(dir, 1)));
            Assert.Equal(3, SharedFileReader.ReadAllLines(Generation(dir, 1)).Length);
        }
        finally
        {
            sink.Dispose();
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void KeepsAllGenerationsMonotonicallyWithoutRenaming()
    {
        string dir = NewTempDir("keep");
        string active = Path.Combine(dir, "trace.jsonl");

        var sink = NewSink(active, maxLines: 1);
        try
        {
            for (int i = 0; i < 5; i++) sink.Write(Line(i));
            sink.Flush();

            Assert.True(File.Exists(Generation(dir, 1)));
            Assert.True(File.Exists(Generation(dir, 2)));
            Assert.True(File.Exists(Generation(dir, 3)));
            Assert.True(File.Exists(Generation(dir, 4)));
            Assert.False(File.Exists(Generation(dir, 5)));

            Assert.Single(SharedFileReader.ReadAllLines(Generation(dir, 1)));
            Assert.Contains("n=0", SharedFileReader.ReadAllText(Generation(dir, 1)));
        }
        finally
        {
            sink.Dispose();
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void PrunesOldestGenerationsBeyondTheCapAndKeepsNumberingMonotonic()
    {
        string dir = NewTempDir("prune");
        string active = Path.Combine(dir, "trace.jsonl");

        var first = NewSink(active, maxLines: 1, maxArchives: 2);
        JsonlSink? second = null;
        try
        {
            for (int i = 0; i < 5; i++) first.Write(Line(i));
            first.Flush();
            first.Dispose();

            Assert.False(File.Exists(Generation(dir, 1)));
            Assert.False(File.Exists(Generation(dir, 2)));
            Assert.True(File.Exists(Generation(dir, 3)));
            Assert.True(File.Exists(Generation(dir, 4)));
            Assert.Contains("n=2", SharedFileReader.ReadAllText(Generation(dir, 3)));
            Assert.Contains("n=3", SharedFileReader.ReadAllText(Generation(dir, 4)));

            second = NewSink(active, maxLines: 1, maxArchives: 2);
            second.Write(Line(5));
            second.Flush();

            Assert.True(File.Exists(Generation(dir, 5)));
            Assert.Contains("n=4", SharedFileReader.ReadAllText(Generation(dir, 5)));
            Assert.False(File.Exists(Generation(dir, 3)));
            Assert.True(File.Exists(Generation(dir, 4)));
        }
        finally
        {
            first.Dispose();
            second?.Dispose();
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void PrunesAnOversizedArchiveAtConstruction()
    {
        string dir = NewTempDir("prune-start");
        string active = Path.Combine(dir, "trace.jsonl");
        Directory.CreateDirectory(Path.Combine(dir, "archive"));
        for (int n = 1; n <= 5; n++)
            File.WriteAllText(Generation(dir, n), "{}\n");

        var sink = NewSink(active, maxLines: 100, maxArchives: 2);
        try
        {
            for (int n = 1; n <= 3; n++)
                Assert.False(File.Exists(Generation(dir, n)));
            Assert.True(File.Exists(Generation(dir, 4)));
            Assert.True(File.Exists(Generation(dir, 5)));
        }
        finally
        {
            sink.Dispose();
            Directory.Delete(dir, recursive: true);
        }
    }


    [Fact]
    [Trait("Category", "regression")]
    public void ACompressedGenerationKeepsItsNumberAndCountsTowardTheCap()
    {
        string dir = NewTempDir("gzip");
        string active = Path.Combine(dir, "trace.jsonl");
        string archive = Path.Combine(dir, "archive");
        Directory.CreateDirectory(archive);
        File.WriteAllText(Generation(dir, 1), "{}\n");
        File.WriteAllText(Path.Combine(archive, "trace.jsonl.0002.gz"), "older");
        File.WriteAllText(Path.Combine(archive, "trace.jsonl.0003.gz"), "newest");
        File.WriteAllText(Path.Combine(archive, "trace.jsonl.notes"), "not a generation");

        var sink = NewSink(active, maxLines: 1, maxArchives: 3);
        try
        {
            sink.Write(Line(0));
            sink.Write(Line(1));
            sink.Flush();

            Assert.True(File.Exists(Generation(dir, 4)));
            Assert.False(File.Exists(Generation(dir, 1)));
            Assert.True(File.Exists(Path.Combine(archive, "trace.jsonl.0002.gz")));
            Assert.True(File.Exists(Path.Combine(archive, "trace.jsonl.0003.gz")));
            Assert.True(File.Exists(Path.Combine(archive, "trace.jsonl.notes")));
        }
        finally
        {
            sink.Dispose();
            Directory.Delete(dir, recursive: true);
        }
    }
    [Fact]
    public void RejectsAZeroArchiveCap()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new JsonlRotationPolicy(10, maxArchives: 0));
    }

    [Fact]
    public void ReSeedsLineCountFromExistingActiveFileOnConstruction()
    {
        string dir = NewTempDir("reseed");
        string active = Path.Combine(dir, "trace.jsonl");

        File.WriteAllText(active, "{}\n{}\n{}\n");

        var sink = NewSink(active, maxLines: 3);
        try
        {
            sink.Write(Line(99));
            sink.Flush();

            Assert.True(File.Exists(Generation(dir, 1)));
            Assert.Equal(3, SharedFileReader.ReadAllLines(Generation(dir, 1)).Length);
            Assert.Single(SharedFileReader.ReadAllLines(active));
        }
        finally
        {
            sink.Dispose();
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ContinuesGenerationNumberingAcrossSinkRestart()
    {
        string dir = NewTempDir("restart");
        string active = Path.Combine(dir, "trace.jsonl");

        var first = NewSink(active, maxLines: 1);
        first.Write(Line(0));
        first.Write(Line(1));
        first.Dispose();

        var second = NewSink(active, maxLines: 1);
        try
        {
            second.Write(Line(2));
            second.Flush();

            Assert.True(File.Exists(Generation(dir, 1)));
            Assert.Contains("n=0", SharedFileReader.ReadAllText(Generation(dir, 1)));
            Assert.True(File.Exists(Generation(dir, 2)));
            Assert.Contains("n=1", SharedFileReader.ReadAllText(Generation(dir, 2)));
        }
        finally
        {
            second.Dispose();
            Directory.Delete(dir, recursive: true);
        }
    }
}
