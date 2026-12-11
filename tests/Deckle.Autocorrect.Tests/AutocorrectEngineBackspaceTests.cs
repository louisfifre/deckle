using System.IO;
using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "integration")]
public sealed class AutocorrectEngineBackspaceTests
{
    private static AutocorrectEngineHarness Corrected()
    {
        var h = new AutocorrectEngineHarness(ScriptedPolicy.Maps("ca", "ça"));
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();
        h.Type("ca ");
        Assert.Single(h.Applied);
        return h;
    }

    [Fact]
    public void ABackspaceRightAfterACorrectionDoesNotRestoreTheTypo()
    {
        using var h = Corrected();

        h.Backspace();

        var call = Assert.Single(h.Injector.Calls);
        Assert.Equal(("ca ", "ça "), call);
        Assert.DoesNotContain(("ça", "ca"), h.Injector.Calls);
    }

    [Fact]
    public void ABackspaceRightAfterACorrectionWritesNoSuppression()
    {
        using var path = new TempDictPath();
        using var dict = new PersonalDictionary(path.Value);
        using var h = new AutocorrectEngineHarness(ScriptedPolicy.Maps("ca", "ça"), dictionary: dict);
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.Type("ca ");
        h.Backspace();

        Assert.False(dict.IsSuppressed("ca", "ça"));
        Assert.Empty(dict.SnapshotSuppressions());
    }

    [Fact]
    public void ABackspaceReopensTheCorrectedWordNotTheTypo()
    {
        using var h = Corrected();

        WordEdit? edited = null;
        h.Tracker.WordEdited += e => edited = e;

        h.Backspace();
        h.Backspace();
        h.Type("o ");

        Assert.NotNull(edited);
        Assert.Equal("ça", edited!.Original);
        Assert.Equal("ço", edited.Replacement);
    }

    [Fact]
    public void ABackspaceLongAfterTheCorrectionBehavesIdentically()
    {
        using var h = Corrected();

        h.TimeMs += 10_000;

        h.Backspace();

        var call = Assert.Single(h.Injector.Calls);
        Assert.Equal(("ca ", "ça "), call);
        Assert.DoesNotContain(("ça", "ca"), h.Injector.Calls);
    }

    [Fact]
    public void AReopenedRetypedWordIsExemptFromTheCommitStage()
    {
        using var h = Corrected();
        var scripted = (ScriptedPolicy)h.Policy;
        Assert.Single(scripted.Calls);

        h.Backspace();
        h.Backspace();
        h.Backspace();
        h.Type("ca ");

        Assert.Single(scripted.Calls);
        Assert.Single(h.Applied);
        Assert.Single(h.Injector.Calls);
    }

    private sealed class TempDictPath : IDisposable
    {
        public string Value { get; } = Path.Combine(
            Path.GetTempPath(), $"deckle-backspace-pdict-{Guid.NewGuid():N}.json");

        public void Dispose()
        {
            if (File.Exists(Value)) File.Delete(Value);
        }
    }
}
