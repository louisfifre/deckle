namespace Deckle.Browser.Views;

public sealed class SuggestionLine(Suggestion suggestion)
{
    public string Title { get; } = suggestion.Title.Length > 0 ? suggestion.Title : suggestion.Domain;
    public string Domain { get; } = suggestion.Domain;
    public string Url { get; } = suggestion.Url;
}
