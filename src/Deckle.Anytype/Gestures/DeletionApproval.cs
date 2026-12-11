namespace Deckle.Anytype;

public interface IDeletionApproval
{
    Task<DeletionApprovalOutcome> RequestAsync(DeletionCandidate candidate, CancellationToken ct);
}

public sealed record DeletionCandidate(string Id, string Name, string TypeKey, int LinkCount);

public enum DeletionApprovalOutcome
{
    Approved,
    Declined,
    Unanswered,
    Unavailable,
}

public static class DeletionApproval
{
    public static IDeletionApproval Current { get; set; } = new NoApproval();

    sealed class NoApproval : IDeletionApproval
    {
        public Task<DeletionApprovalOutcome> RequestAsync(DeletionCandidate candidate, CancellationToken ct) =>
            Task.FromResult(DeletionApprovalOutcome.Unavailable);
    }
}
