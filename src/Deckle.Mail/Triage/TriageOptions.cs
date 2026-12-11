namespace Deckle.Mail;

public sealed record TriageOptions
{
    public TimeSpan ClickGuard { get; init; } = TimeSpan.FromMilliseconds(500);

    public TimeSpan TreatedRowLifetime { get; init; } = TimeSpan.FromHours(1);
}
