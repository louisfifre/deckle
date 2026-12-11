namespace Deckle.Contributions;

public sealed class ContributionRegistrationException(string reason, string id)
    : InvalidOperationException($"Contribution '{id}' refused: {reason}.")
{
    public string Reason { get; } = reason;

    public string Id { get; } = id;
}
