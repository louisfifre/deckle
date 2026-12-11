using System.Collections.Generic;
using System.IO;
using System.Linq;
using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public class EffectiveLexiconTests
{
    private const string BaseTsv =
        "chat\t100\nhebergeur\t0.5\nconnexion\t30\n";

    private const string PackTsv =
        "hebergeur\t0.87\nqubit\t0.2\nplugin\t0.2\n";

    private const string OtherPackTsv =
        "qubit\t5\nvecteur\t0.2\n";

    private static FrequencyLexicon Lexicon(string tsv) =>
        FrequencyLexicon.LoadTsv(new StringReader(tsv));

    [Fact]
    public void Compose_AddsPackFormsAbsentFromTheBase()
    {
        var effective = EffectiveLexicon.Compose(Lexicon(BaseTsv), [Lexicon(PackTsv)]);

        Assert.True(effective.Contains("qubit"));
        Assert.Equal(0.2, effective.FrequencyOf("qubit"));
    }

    [Fact]
    public void Compose_KeepsBaseFormsThePackDoesNotCarry()
    {
        var effective = EffectiveLexicon.Compose(Lexicon(BaseTsv), [Lexicon(PackTsv)]);

        Assert.Equal(100, effective.FrequencyOf("chat"));
        Assert.Equal(30, effective.FrequencyOf("connexion"));
    }

    [Fact]
    public void Compose_KeepsTheHighestFrequencyOnASharedForm()
    {
        var effective = EffectiveLexicon.Compose(Lexicon(BaseTsv), [Lexicon(PackTsv)]);

        Assert.Equal(0.87, effective.FrequencyOf("hebergeur"));
    }

    [Fact]
    public void Compose_NeverDemotesABaseFormBelowItsOwnFrequency()
    {
        var packUnderTheBase = Lexicon("chat\t0.2\n");

        var effective = EffectiveLexicon.Compose(Lexicon(BaseTsv), [packUnderTheBase]);

        Assert.Equal(100, effective.FrequencyOf("chat"));
    }

    [Fact]
    public void Compose_IsIndependentOfPackOrder()
    {
        var forward = EffectiveLexicon.Compose(
            Lexicon(BaseTsv), [Lexicon(PackTsv), Lexicon(OtherPackTsv)]);
        var reversed = EffectiveLexicon.Compose(
            Lexicon(BaseTsv), [Lexicon(OtherPackTsv), Lexicon(PackTsv)]);

        Assert.Equal(forward.Count, reversed.Count);
        foreach (var (form, frequency) in forward.Entries)
            Assert.Equal(frequency, reversed.FrequencyOf(form));
    }

    [Fact]
    public void Compose_IsIdempotentOverARepeatedPack()
    {
        var once = EffectiveLexicon.Compose(Lexicon(BaseTsv), [Lexicon(PackTsv)]);
        var twice = EffectiveLexicon.Compose(
            Lexicon(BaseTsv), [Lexicon(PackTsv), Lexicon(PackTsv)]);

        Assert.Equal(once.Count, twice.Count);
        foreach (var (form, frequency) in once.Entries)
            Assert.Equal(frequency, twice.FrequencyOf(form));
    }

    [Fact]
    public void Compose_WithNoPackReturnsTheBaseLexiconUnchanged()
    {
        var baseLexicon = Lexicon(BaseTsv);

        var effective = EffectiveLexicon.Compose(baseLexicon, []);

        Assert.Same(baseLexicon, effective);
    }

    [Fact]
    public void Compose_ExcludesAWordTheBaseLexiconCarries()
    {
        var effective = EffectiveLexicon.Compose(Lexicon(BaseTsv), [], ["connexion"]);

        Assert.False(effective.Contains("connexion"));
        Assert.Equal(0.0, effective.FrequencyOf("connexion"));
    }

    [Fact]
    public void Compose_ExcludesAWordOnlyAPackCarries()
    {
        var effective = EffectiveLexicon.Compose(Lexicon(BaseTsv), [Lexicon(PackTsv)], ["qubit"]);

        Assert.False(effective.Contains("qubit"));
    }

    [Fact]
    public void Compose_ExcludesAWordBothSourcesCarry()
    {
        var effective = EffectiveLexicon.Compose(
            Lexicon(BaseTsv), [Lexicon(PackTsv)], ["hebergeur"]);

        Assert.False(effective.Contains("hebergeur"));
    }

    [Fact]
    public void Compose_LeavesEveryOtherFormAloneWhenExcluding()
    {
        var effective = EffectiveLexicon.Compose(
            Lexicon(BaseTsv), [Lexicon(PackTsv)], ["qubit"]);

        Assert.Equal(100, effective.FrequencyOf("chat"));
        Assert.Equal(0.87, effective.FrequencyOf("hebergeur"));
        Assert.True(effective.Contains("plugin"));
    }

    [Fact]
    public void Compose_IgnoresAnExclusionNoSourceCarries()
    {
        var effective = EffectiveLexicon.Compose(
            Lexicon(BaseTsv), [], ["motquinexistepas"]);

        Assert.Equal(3, effective.Count);
    }

    [Theory]
    [InlineData("Connexion", "connexion")]
    [InlineData("  qubit  ", "qubit")]
    public void NormalizeExcludedWord_SpellsAWordTheWayTheLexiconDoes(
        string typed, string expected)
    {
        Assert.Equal(expected, AutocorrectSettings.NormalizeExcludedWord(typed));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("deux mots")]
    [InlineData(null)]
    public void NormalizeExcludedWord_RefusesWhatCannotNameASingleForm(string? typed)
    {
        Assert.Null(AutocorrectSettings.NormalizeExcludedWord(typed));
    }

    [Fact]
    public void WithExclusion_KeepsTheRegisterSortedAndFreeOfDuplicates()
    {
        List<string> register = AutocorrectSettings.WithExclusion([], "qubit");
        register = AutocorrectSettings.WithExclusion(register, "chat");
        register = AutocorrectSettings.WithExclusion(register, "qubit");

        Assert.Equal(["chat", "qubit"], register);
    }

    [Fact]
    public void WithoutExclusion_PutsTheWordBack()
    {
        List<string> register = AutocorrectSettings.WithExclusion(["chat", "qubit"], "plugin");

        Assert.Equal(["chat", "plugin", "qubit"], register);
        Assert.Equal(["chat", "qubit"], AutocorrectSettings.WithoutExclusion(register, "plugin"));
    }

    [Fact]
    public void OnDeserialized_NormalizesAndDeduplicatesTheRegister()
    {
        var settings = new AutocorrectSettings
        {
            ExcludedWords = ["Qubit", "qubit", "  Chat ", "", "deux mots"],
        };

        settings.OnDeserialized();

        Assert.Equal(["qubit", "chat"], settings.ExcludedWords);
    }

    private static readonly IReadOnlySet<string> NoLanguages =
        new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void EffectiveLexiconKey_ChangesWithTheExclusionRegister()
    {
        var none = new AutocorrectSettings();
        var one = new AutocorrectSettings { ExcludedWords = ["qubit"] };

        Assert.NotEqual(
            DomainActivation.EffectiveLexiconKey(none, NoLanguages),
            DomainActivation.EffectiveLexiconKey(one, NoLanguages));
    }

    [Fact]
    public void EffectiveLexiconKey_IgnoresExclusionOrder()
    {
        var forward = new AutocorrectSettings { ExcludedWords = ["qubit", "chat"] };
        var reversed = new AutocorrectSettings { ExcludedWords = ["chat", "qubit"] };

        Assert.Equal(
            DomainActivation.EffectiveLexiconKey(forward, NoLanguages),
            DomainActivation.EffectiveLexiconKey(reversed, NoLanguages));
    }

    [Fact]
    public void DomainPacks_FollowTheSystemLanguagesUntilTheUserDecides()
    {
        var settings = new AutocorrectSettings();

        Assert.Empty(DomainActivation.ActiveIn(settings, NoLanguages));
        Assert.Equal(
            DomainPack.Shipped,
            DomainActivation.ActiveIn(
                settings,
                LanguagesOf(DomainPack.Shipped.Select(pack => pack.Language).ToArray())));
    }

    [Fact]
    public void DomainPacks_ActiveInReturnsTheShippedPackOnceActivated()
    {
        DomainPack shipped = DomainPack.Shipped[0];
        var settings = new AutocorrectSettings
        {
            DomainPacks = new Dictionary<string, bool> { [shipped.Id] = true },
        };

        Assert.Equal([shipped], DomainActivation.ActiveIn(settings, NoLanguages));
    }

    [Fact]
    public void EffectiveLexiconKey_IgnoresIdsNoBuildShips()
    {
        var bare = new AutocorrectSettings();
        var fanciful = new AutocorrectSettings
        {
            DomainPacks = new Dictionary<string, bool> { ["fr-med"] = true },
        };

        Assert.Equal(
            DomainActivation.EffectiveLexiconKey(bare, NoLanguages),
            DomainActivation.EffectiveLexiconKey(fanciful, NoLanguages));
    }

    [Fact]
    public void EffectiveLexiconKey_ChangesWhenAPackIsDeactivated()
    {
        var active = new AutocorrectSettings
        {
            DomainPacks = new Dictionary<string, bool> { ["fr-it"] = true },
        };
        var inactive = new AutocorrectSettings
        {
            DomainPacks = new Dictionary<string, bool> { ["fr-it"] = false },
        };

        Assert.NotEqual(
            DomainActivation.EffectiveLexiconKey(active, NoLanguages),
            DomainActivation.EffectiveLexiconKey(inactive, NoLanguages));
    }

    private static IReadOnlySet<string> LanguagesOf(params string[] languages) =>
        new HashSet<string>(languages, System.StringComparer.OrdinalIgnoreCase);
}
