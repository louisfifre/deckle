namespace Deckle.Anytype.Mcp;

internal sealed record McpRequestRateLimit
{
    public static McpRequestRateLimit Default { get; } =
        new(permitLimit: 60, window: TimeSpan.FromMinutes(1), queueLimit: 30);

    public McpRequestRateLimit(int permitLimit, TimeSpan window, int queueLimit = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(permitLimit, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(queueLimit);
        if (window <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(window));

        PermitLimit = permitLimit;
        Window = window;
        QueueLimit = queueLimit;
    }

    public int PermitLimit { get; }

    public TimeSpan Window { get; }

    public int QueueLimit { get; }

    public TimeSpan ReplenishmentInterval => Window / PermitLimit;
}
