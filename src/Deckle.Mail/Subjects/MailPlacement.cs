namespace Deckle.Mail;

internal static class MailPlacement
{
    public static (MailPlace Place, SetAsideReason? Reason) Place(
        Mail mail,
        MailJudgment judgment,
        IReadOnlySet<SortingCorrection> corrections)
    {
        if (!mail.SenderVerified)
        {
            return (MailPlace.Triage, null);
        }

        if (judgment.Unreadable is not null)
        {
            return (MailPlace.Triage, null);
        }

        if (judgment.Place != MailPlace.SetAside)
        {
            return (judgment.Place, null);
        }

        var reason = judgment.SetAsideReason!.Value;
        if (judgment.Doubtful || corrections.Contains(SortingCorrection.For(mail.From.Address, reason)))
        {
            return (MailPlace.Triage, null);
        }

        return (MailPlace.SetAside, reason);
    }
}
