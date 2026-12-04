using System.Text.RegularExpressions;
using Deckle.Mail.Sorting.Extraction;
using Deckle.Mail.Sorting.Reading;
using Xunit;

namespace Deckle.Mail.Sorting.Tests;

[Trait("Category", "unit")]
public class CorpusChainTests
{
    public static TheoryData<string> CaseIds() => Corpus.Ids();

    internal static ReadMail ReadCase(CorpusCase corpusCase)
    {
        using var stream = File.OpenRead(corpusCase.EmlPath);
        return MailReader.Read(stream, "perso");
    }

    /// <summary>The place the core gives the judgment: its own rules for doubt, unverified sender and unread mail.</summary>
    internal static MailPlace CorePlace(ReadMail read, MailJudgment judgment)
    {
        var change = TriageState.Empty.Sort(read.Envelope, judgment, read.Envelope.ReceivedAt);
        return change.State.Subjects.Values.Single().Place;
    }

    [Theory]
    [MemberData(nameof(CaseIds))]
    public void TheOraclesFactsLandEveryMailInItsExpectedPlace(string id)
    {
        var corpusCase = Corpus.Load(id);
        var read = ReadCase(corpusCase);

        var outcome = new MailSorter(new OracleEngine(corpusCase.Expected), "oracle", CorpusOwner.Masker())
            .Sort(read, CancellationToken.None);

        var place = CorePlace(read, outcome.Judgment);
        var accepted = corpusCase.Expected.AcceptablePlaces.Append(corpusCase.Expected.Place);
        Assert.True(accepted.Contains(place), $"{id}: landed in {place}, expected {corpusCase.Expected.Place} (failure: {outcome.Failure})");
    }

    [Theory]
    [MemberData(nameof(CaseIds))]
    public void NothingThatIdentifiesTheOwnerIsSentToTheModel(string id)
    {
        var corpusCase = Corpus.Load(id);
        var read = ReadCase(corpusCase);
        var engine = FakeEngine.Replying("{}");

        new MailSorter(engine, "m", CorpusOwner.Masker()).Sort(read, CancellationToken.None);

        if (read.Unreadable is not null)
        {
            Assert.Empty(engine.Requests);
            return;
        }

        var sent = engine.Requests.Single().UserText;
        foreach (var value in new[]
        {
            "camille@example.com", "achats@example.com", "camille.martin@example.org",
            "Camille Martin", "Martin Camille", "Camille", "Martin", "06 39 98 12 34", "0639981234", "12 rue des Exemples",
        })
        {
            // As a word of its own: "Saint-Martin" holds the family name, "saintmartin" does not.
            var word = @"(?<![\p{L}\p{N}])" + Regex.Escape(value) + @"(?![\p{L}\p{N}])";
            Assert.False(Regex.IsMatch(sent, word, RegexOptions.IgnoreCase), $"{id}: the text sent holds \"{value}\"");
        }
    }
}
