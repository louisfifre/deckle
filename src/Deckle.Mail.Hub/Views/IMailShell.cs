namespace Deckle.Mail.Hub;

public interface IMailShell
{
    TriageSession Session { get; }

    void Go(MailDestination destination);

    void GoBack();
}

public sealed record MailPageArgs(IMailShell Shell, MailDestination Destination);
