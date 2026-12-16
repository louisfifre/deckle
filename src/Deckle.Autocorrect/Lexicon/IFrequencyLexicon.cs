namespace Deckle.Autocorrect;

public interface IFrequencyLexicon
{
    bool Contains(string lowerForm);

    double FrequencyOf(string lowerForm);
}
