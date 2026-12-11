namespace Deckle.Mail;

public sealed record SortingCorrection
{
    private SortingCorrection(string senderAddress, SetAsideReason reason)
    {
        SenderAddress = senderAddress;
        Reason = reason;
    }

    public string SenderAddress { get; }

    public SetAsideReason Reason { get; }

    public static SortingCorrection For(string senderAddress, SetAsideReason reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(senderAddress);
        return new SortingCorrection(senderAddress.Trim().ToLowerInvariant(), reason);
    }
}
