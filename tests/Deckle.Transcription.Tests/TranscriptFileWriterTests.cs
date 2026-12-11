using Deckle.Transcription;
using Xunit;

namespace Deckle.Transcription.Tests;

[Trait("Category", "unit")]
public class TranscriptFileWriterTests
{
    private const string Dir = @"C:\out";

    private static string InDir(string name) => Path.Combine(Dir, name);

    [Fact]
    public void NoCollisionKeepsThePlainName()
    {
        var taken = new HashSet<string>();

        string target = TranscriptFileWriter.ResolveTargetPath("meeting", Dir, taken.Contains);

        Assert.Equal(InDir("meeting.txt"), target);
    }

    [Fact]
    public void OneCollisionAppendsTwo()
    {
        var taken = new HashSet<string> { InDir("meeting.txt") };

        string target = TranscriptFileWriter.ResolveTargetPath("meeting", Dir, taken.Contains);

        Assert.Equal(InDir("meeting (2).txt"), target);
    }

    [Fact]
    public void ChainOfCollisionsAppendsThree()
    {
        var taken = new HashSet<string> { InDir("meeting.txt"), InDir("meeting (2).txt") };

        string target = TranscriptFileWriter.ResolveTargetPath("meeting", Dir, taken.Contains);

        Assert.Equal(InDir("meeting (3).txt"), target);
    }

    [Fact]
    public void NameAlreadyContainingSuffixIsKeptVerbatimWhenFree()
    {
        var taken = new HashSet<string>();

        string target = TranscriptFileWriter.ResolveTargetPath("meeting (2)", Dir, taken.Contains);

        Assert.Equal(InDir("meeting (2).txt"), target);
    }

}
