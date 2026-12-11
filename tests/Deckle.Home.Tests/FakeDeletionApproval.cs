using Deckle.Anytype;

namespace Deckle.Home.Tests;

internal sealed class FakeDeletionApproval(
    DeletionApprovalOutcome outcome,
    Action? whileAsking = null,
    bool neverAnswersInTime = false) : IDeletionApproval
{
    public List<DeletionCandidate> Asked { get; } = [];

    public Task<DeletionApprovalOutcome> RequestAsync(DeletionCandidate candidate, CancellationToken ct)
    {
        Asked.Add(candidate);
        whileAsking?.Invoke();

        if (neverAnswersInTime) throw new OperationCanceledException();
        return Task.FromResult(outcome);
    }
}