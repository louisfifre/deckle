using Deckle.Anytype;
using Xunit;

namespace Deckle.Anytype.Tests;

[Trait("Category", "unit")]
public class MarkdownBodyTests
{
    [Theory]
    [InlineData("- un\n    - un.a\n    - un.b\n- deux", "- un\n  - un.a\n  - un.b\n- deux")]
    [InlineData("- a\n    - b\n        - c\n    - d", "- a\n  - b\n    - c\n  - d")]
    [InlineData("1. un\n    - un.a\n2. deux\n    1. deux.a", "1. un\n   - un.a\n2. deux\n   1. deux.a")]
    [InlineData("- [ ] case\n    - [x] case.a", "- [ ] case\n  - [x] case.a")]
    [InlineData("- a\n\t- b", "- a\n  - b")]
    [InlineData("  - a\n  - b", "- a\n- b")]
    [InlineData("- a\n - b", "- a\n- b")]
    [InlineData("10. dix\n    - dix.a", "10. dix\n    - dix.a")]
    [InlineData("- a\n* * *\n  - b", "- a\n* * *\n- b")]
    [InlineData("Texte\n\n    - code", "Texte\n\n    - code")]
    public void ReindentListsPutsEachItemAtItsParentsContentColumn(string sent, string expected)
    {
        Assert.Equal(expected, MarkdownBody.ReindentLists(sent));
    }

    [Fact]
    public void ReindentListsLeavesParagraphsAndCodeFencesAlone()
    {
        const string text = "Texte\n    indenté\n```\n    - pas une liste\n```\n- a\nFin";

        Assert.Equal(text, MarkdownBody.ReindentLists(text));
    }

    [Theory]
    [InlineData("_slot et slot_", "\\_slot et slot\\_")]
    [InlineData("__init__ et due_date", "\\_\\_init\\_\\_ et due_date")]
    [InlineData("deja\\_echappe", "deja\\_echappe")]
    [InlineData("`code_garde` puis _cle", "`code_garde` puis \\_cle")]
    [InlineData("``a_`b`` _d", "``a_`b`` \\_d")]
    [InlineData("```\nx_y\n```", "```\nx_y\n```")]
    [InlineData("<https://x.com/_a_> et _b", "<https://x.com/_a_> et \\_b")]
    [InlineData("voir https://x.com/_a puis _b", "voir https://x.com/_a puis \\_b")]
    [InlineData("[_lien_](https://x.com/_a) _b", "[\\_lien\\_](https://x.com/_a) \\_b")]
    [InlineData("<_pas une adresse_>", "<\\_pas une adresse\\_>")]
    [InlineData("*vrai italique*", "*vrai italique*")]
    public void EscapeUnderscoresKeepsEveryBareUnderscoreLiteral(string sent, string expected)
    {
        Assert.Equal(expected, MarkdownBody.EscapeUnderscores(sent));
    }

    [Fact]
    public void SectionContentMatchesReadsListNestingByStructureNotBySpaces()
    {
        const string reread = "## État\n1. un\n    - un.a\n- [ ] case\n  - [ ] case.a";

        Assert.True(MarkdownBody.SectionContentMatches(reread, "État", "1. un\n   - un.a\n- [ ] case\n    - [ ] case.a"));
        Assert.False(MarkdownBody.SectionContentMatches(reread, "État", "1. un\n- un.a\n- [ ] case\n  - [ ] case.a"));
    }

    [Fact]
    public void ReplaceSectionRewritesOnlyTheTargetAndCopiesSiblingsVerbatim()
    {
        const string body = "# Tâche\n\n## État\nÀ faire.\n\n## Notes\nrien à signaler";

        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(body, "État", "En cours.");

        Assert.Equal(MarkdownBody.EditStatus.Replaced, edit.Status);
        Assert.Equal("# Tâche\n\n## État\nEn cours.\n\n## Notes\nrien à signaler", edit.Body);
    }

    [Fact]
    public void ReplaceSectionAtEndOfDocumentRunsToEof()
    {
        const string body = "## Un\nalpha\n## Deux\nomega";

        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(body, "Deux", "nouveau");

        Assert.Equal("## Un\nalpha\n## Deux\nnouveau", edit.Body);
    }

    [Fact]
    public void ReplaceSectionAbsorbsDeeperSubHeadingsButStopsAtSameLevel()
    {
        const string body = "## Groupe\n### enfant\ndétail\n## Suivant\nqueue";

        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(body, "Groupe", "résumé");

        Assert.Equal("## Groupe\nrésumé\n## Suivant\nqueue", edit.Body);
    }

    [Fact]
    public void ReplaceSectionWithEmptyContentLeavesTheBareHeading()
    {
        const string body = "## A\nx\n## B\ny";

        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(body, "A", "");

        Assert.Equal("## A\n## B\ny", edit.Body);
    }

    [Fact]
    public void ReplaceSectionMatchesThroughAnytypeUnderscoreEscapingAndCase()
    {
        const string body = "### entropy\\_thold   \nancien\n### autre\nz";

        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(body, "ENTROPY_THOLD", "nouveau");

        Assert.Equal(MarkdownBody.EditStatus.Replaced, edit.Status);
        Assert.Equal("### entropy\\_thold   \nnouveau\n### autre\nz", edit.Body);
    }

    [Fact]
    public void ReplaceSectionReturnsNotFoundWhenNoHeadingMatchesAndLeavesBodyUntouched()
    {
        const string body = "## Présent\ncorps";

        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(body, "Absent", "x");

        Assert.Equal(MarkdownBody.EditStatus.NotFound, edit.Status);
        Assert.Equal(body, edit.Body);
    }

    [Fact]
    public void ReplaceSectionReturnsAmbiguousWhenTheHeadingTextRepeats()
    {
        const string body = "## Doublon\na\n## Doublon\nb";

        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(body, "Doublon", "x");

        Assert.Equal(MarkdownBody.EditStatus.Ambiguous, edit.Status);
        Assert.Equal(2, edit.MatchCount);
        Assert.Equal(body, edit.Body);
    }

    [Fact]
    public void ReplaceSectionIgnoresNonHeadingHashes()
    {
        const string body = "regular #tag line\n## Vrai\ncorps";

        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(body, "tag", "x");

        Assert.Equal(MarkdownBody.EditStatus.NotFound, edit.Status);
    }

    [Fact]
    public void SectionContentMatchesThroughEscapingAndTrailingWhitespace()
    {
        const string reread = "## État\nEn cours sur module\\_X.   \n## Fin\nz";

        Assert.True(MarkdownBody.SectionContentMatches(reread, "État", "En cours sur module_X."));
    }

    [Fact]
    public void SectionContentMatchesIgnoresBlankLineReflow()
    {
        const string reread = "## État\n\nligne une\n\nligne deux\n";

        Assert.True(MarkdownBody.SectionContentMatches(reread, "État", "ligne une\nligne deux"));
    }

    [Fact]
    public void SectionContentMatchesIsFalseOnContentDrift()
    {
        const string reread = "## État\nautre chose";

        Assert.False(MarkdownBody.SectionContentMatches(reread, "État", "ce que je voulais"));
    }

    [Fact]
    public void SectionContentMatchesIsFalseWhenTheHeadingVanished()
    {
        const string reread = "## Autre\nx";

        Assert.False(MarkdownBody.SectionContentMatches(reread, "État", "x"));
    }

    [Fact]
    public void HeadingTextsListsEveryHeadingNormalizedInDocumentOrder()
    {
        const string body = "# Titre\ncorps\n## Groupe\\_un   \nx\n### sous\ny";

        Assert.Equal(
            new[] { "Titre", "Groupe_un", "sous" },
            MarkdownBody.HeadingTexts(body));
    }

    [Fact]
    public void TryReadSectionReturnsTheRawContentUpToTheNextHeadingOfTheSameLevel()
    {
        const string body = "## Un\nalpha\\_x   \n### sous\nbeta\n## Deux\nomega";

        Assert.True(MarkdownBody.TryReadSection(body, "un", out string content));
        Assert.Equal("alpha\\_x   \n### sous\nbeta", content);
    }

    [Fact]
    public void TryReadSectionIsFalseWhenNoHeadingMatches()
    {
        Assert.False(MarkdownBody.TryReadSection("## Un\nalpha", "Absent", out string content));
        Assert.Equal("", content);
    }

    [Fact]
    public void PreambleIsTheLinesBeforeTheFirstHeading()
    {
        Assert.Equal("Intro\n", MarkdownBody.Preamble("Intro\n\n## A\nx"));
    }

    [Fact]
    public void PreambleIsTheWholeBodyWhenItHasNoHeading()
    {
        const string body = "Texte\n#tag ici";

        Assert.Equal(body, MarkdownBody.Preamble(body));
    }

    [Fact]
    public void PreambleIsEmptyWhenTheBodyOpensOnAHeading()
    {
        Assert.Equal("", MarkdownBody.Preamble("## A\nx"));
    }

    [Fact]
    public void OutlineListsEveryHeadingWithItsLevelAndCleanedContentSizeSubSectionsIncluded()
    {
        const string body = "# Titre\nintro\n## A\nabc\n### A1\nxy\n## B\n---\n";

        Assert.Equal(
            new[]
            {
                new MarkdownBody.Section(1, "Titre", 29),
                new MarkdownBody.Section(2, "A", 13),
                new MarkdownBody.Section(3, "A1", 2),
                new MarkdownBody.Section(2, "B", 0),
            },
            MarkdownBody.Outline(body));
    }

    [Fact]
    public void OutlineNormalizesHeadingsAndMeasuresUnescapedContent()
    {
        const string body = "#tag line\n## Entropy\\_thold   \ncorps\\_x";

        Assert.Equal(
            new[] { new MarkdownBody.Section(2, "Entropy_thold", 7) },
            MarkdownBody.Outline(body));
    }

    [Fact]
    public void OutlineOfABodyWithoutHeadingsIsEmpty()
    {
        Assert.Empty(MarkdownBody.Outline("Texte seul.\n- [ ] une case"));
    }

    [Fact]
    public void ChecklistItemsReturnsTheItemsInOrderUnescapedAndSkipsEmptySlots()
    {
        const string body =
            "- [x] fait\n  * [ ] module\\_X   \n+ [X] Majuscule\n- [ ] \n- [ ]\nTexte\n- pas une case";

        Assert.Equal(
            new[]
            {
                new MarkdownBody.ChecklistItem(true, "fait"),
                new MarkdownBody.ChecklistItem(false, "module_X"),
                new MarkdownBody.ChecklistItem(true, "Majuscule"),
            },
            MarkdownBody.ChecklistItems(body));
    }

    [Fact]
    public void ChecklistItemsOfABodyWithoutACheckboxIsEmpty()
    {
        Assert.Empty(MarkdownBody.ChecklistItems("- une puce\nTexte\n## Titre"));
    }

    [Fact]
    public void TryChecklistLineLocatesTheBoxCharacterAndTrimsTheLabel()
    {
        Assert.True(MarkdownBody.TryChecklistLine("  - [x]  libellé  ", out int box, out string label));
        Assert.Equal(5, box);
        Assert.Equal("libellé", label);

        Assert.False(MarkdownBody.TryChecklistLine("- [?] inconnu", out _, out _));
    }

    [Fact]
    public void CleanUnescapesDropsTrailingSpacesBlankLinesAndDividers()
    {
        const string raw = "a\\_b   \n\n---\n  \n---   \n  - c\\*d\\|e\\`f\\\\g  \nh";

        Assert.Equal("a_b\n  - c*d|e`f\\g\nh", MarkdownBody.Clean(raw));
    }

    [Fact]
    public void CleanOfOnlyLayoutIsEmpty()
    {
        Assert.Equal("", MarkdownBody.Clean("\n---\n   \n"));
    }

    [Fact]
    public void CleanDropsTheSpacedDividerOfTheV2Render()
    {
        Assert.Equal("a\nb", MarkdownBody.Clean("a   \n --- \nb   \n"));
    }

    [Fact]
    public void DropTitleRemovesTheLeadingLevelOneHeadingThatSpellsTheName()
    {
        Assert.Equal(" --- \ncorps", MarkdownBody.DropTitle("# Ma tâche   \n --- \ncorps", "Ma tâche"));
    }

    [Fact]
    public void DropTitleRemovesALeadingPlainLineThatSpellsTheName()
    {
        Assert.Equal("Idée longue…\ncorps", MarkdownBody.DropTitle("Idée…   \nIdée longue…\ncorps", "Idée…"));
    }

    [Theory]
    [InlineData("# Autre\ncorps", "Ma tâche")]
    [InlineData("Autre\ncorps", "Ma tâche")]
    [InlineData("## Ma tâche\ncorps", "Ma tâche")]
    [InlineData("corps\n# Ma tâche", "Ma tâche")]
    [InlineData("# Journal 2026-07-21\ncorps", "")]
    public void DropTitleLeavesABodyWhoseFirstLineIsNotTheTitle(string body, string name)
    {
        Assert.Equal(body, MarkdownBody.DropTitle(body, name));
    }

    [Fact]
    public void DropSnippetHeaderRemovesTheCutHeaderTheBodyRepeats()
    {
        Assert.Equal("Titre   \nTexte entier.   ",
            MarkdownBody.DropSnippetHeader("Titre\n\nTexte…   \nTitre   \nTexte entier.   "));
    }

    [Theory]
    [InlineData("Titre\nTexte entier.")]
    [InlineData("Peut-être…   \nAutre chose.")]
    [InlineData("Titre\n\nTexte…   \nAutre titre   \nTexte entier.")]
    [InlineData("Titre\n\nTexte…   \nTitre")]
    public void DropSnippetHeaderLeavesABodyItDoesNotRepeat(string body)
    {
        Assert.Equal(body, MarkdownBody.DropSnippetHeader(body));
    }

    [Fact]
    public void JournalEntriesGroupAStampWithTheTextAfterIt()
    {
        string body =
            "# Journal 2026-07-21\n- ancienne\n" +
            "2026-07-21 10:00   \n\npremière   \n\n---\n" +
            "2026-07-21 11:30\n\nseconde\n\nsuite\n" +
            "2026-07-21 12:00";

        Assert.Equal(
            ["- ancienne", "2026-07-21 10:00 · première", "2026-07-21 11:30 · seconde\nsuite", "2026-07-21 12:00"],
            MarkdownBody.JournalEntries(body));
    }

    [Fact]
    public void JournalEntriesTakeOnlyAWholeStampLineAsAStamp()
    {
        Assert.Equal(
            ["- 2026-07-21 10:00 fait", "2026-07-21 10:00 fait"],
            MarkdownBody.JournalEntries("- 2026-07-21 10:00 fait\n2026-07-21 10:00 fait"));
    }

    [Fact]
    public void JournalEntriesLeaveTheDividerBetweenEntriesOut()
    {
        string body =
            "# Journal 2026-10-22   \n2026-10-22 23:01   \nPremière.   \n --- \n2026-10-23 00:36   \nDeuxième.   \n";

        Assert.Equal(
            ["2026-10-22 23:01 · Première.", "2026-10-23 00:36 · Deuxième."],
            MarkdownBody.JournalEntries(body));
    }

    [Fact]
    public void UnescapeDropsTheBackslashBeforeAnyAsciiPunctuation()
    {
        Assert.Equal("[…] (a) #1 ! a.b", MarkdownBody.Unescape("\\[…\\] \\(a\\) \\#1 \\! a\\.b"));
    }

    [Fact]
    public void UnescapeLeavesABackslashThatEscapesNothingAlone()
    {
        Assert.Equal("module_X * \\q", MarkdownBody.Unescape("module\\_X \\* \\q"));
    }

    const string FencedBody =
        "## A\n```sh\n# not a heading\n- [ ] not a task\n```\n## B\nx";

    [Fact]
    [Trait("Category", "regression")]
    public void AHashLineInsideACodeFenceIsNotAHeading()
    {
        Assert.Equal(["A", "B"], MarkdownBody.Outline(FencedBody).Select(s => s.Heading));
        Assert.Equal(["A", "B"], MarkdownBody.HeadingTexts(FencedBody));
        Assert.Equal("```\n# code\n```\ntexte", MarkdownBody.Preamble("```\n# code\n```\ntexte\n## A"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void ReplaceSectionCarriesAFenceAndItsHashLinesAlongWithTheSection()
    {
        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(FencedBody, "A", "neuf");

        Assert.Equal(MarkdownBody.EditStatus.Replaced, edit.Status);
        Assert.Equal("## A\nneuf\n## B\nx", edit.Body);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void TryReadSectionReturnsTheWholeFenceUnderItsHeading()
    {
        Assert.True(MarkdownBody.TryReadSection(FencedBody, "A", out string content));
        Assert.Equal("```sh\n# not a heading\n- [ ] not a task\n```", content);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AChecklistLineInsideACodeFenceIsNotASubtask()
    {
        Assert.Empty(MarkdownBody.ChecklistItems(FencedBody));
        Assert.Contains("- [ ] not a task", MarkdownBody.WithoutChecklistLines(FencedBody));
        Assert.DoesNotContain("- [ ] vrai", MarkdownBody.WithoutChecklistLines("- [ ] vrai\ntexte"));
    }

    [Theory]
    [InlineData("~~~\n# code\n~~~\n## B", 1)]
    [InlineData("````\n```\n# code\n```\n````\n## B", 1)]
    [InlineData("```\n# code (fence never closed)", 0)]
    [InlineData("```` \n# code\n```\n## still code\n````\n## B", 1)]
    [InlineData("a ```not a fence``` b\n# vrai titre", 1)]
    public void AFenceClosesOnlyOnAMatchingRunAndAnUnclosedOneRunsToTheEnd(string body, int headings)
    {
        Assert.Equal(headings, MarkdownBody.Outline(body).Count);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void JournalEntriesKeepAnEntryWhoseTextOpensWithAHash()
    {
        string body =
            "# Journal 2026-07-21\n" +
            "2026-07-21 10:00\n\n# note\n\n" +
            "2026-07-21 11:00\n\npremière\n\n# suite en titre";

        Assert.Equal(
            ["2026-07-21 10:00 · # note", "2026-07-21 11:00 · première\n# suite en titre"],
            MarkdownBody.JournalEntries(body));
    }
    [Fact]
    [Trait("Category", "regression")]
    public void ReplaceSectionOfACrlfBodyKeepsEveryLineEndingCrlf()
    {
        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection(
            "## A\r\nold\r\n## B\r\nz\r\n", "A", "new\nsecond");

        Assert.Equal("## A\r\nnew\r\nsecond\r\n## B\r\nz\r\n", edit.Body);
    }

    [Fact]
    public void ReplaceSectionOfACrlfBodyEndingInTheSectionAddsNoStrayCarriageReturn()
    {
        MarkdownBody.SectionEdit edit = MarkdownBody.ReplaceSection("## A\r\nold", "A", "new\nsecond");

        Assert.Equal("## A\r\nnew\r\nsecond", edit.Body);
    }

    [Fact]
    public void ReplaceSectionOfALfBodyStaysLf()
    {
        Assert.Equal(
            "## A\nnew\nsecond\n## B",
            MarkdownBody.ReplaceSection("## A\nold\n## B", "A", "new\r\nsecond").Body);
    }

    [Theory]
    [InlineData("## A ##", "A")]
    [InlineData("## A ##   ", "A")]
    [InlineData("## C#", "C#")]
    [InlineData("## A\\#", "A#")]
    [InlineData("## ##", "")]
    public void ClosingAtxHashesAreNotPartOfTheHeadingText(string line, string text)
    {
        Assert.Equal([text], MarkdownBody.HeadingTexts(line));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AHeadingWithClosingHashesIsFoundByItsText()
    {
        Assert.True(MarkdownBody.TryReadSection("## A ##\ncorps", "A", out string content));
        Assert.Equal("corps", content);
    }}
