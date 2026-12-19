using System.Collections.Immutable;

namespace Deckle.Mail;

public sealed record Mailbox(string Id, string Address, string? Name = null)
{
    public IReadOnlyList<MailAlias> Aliases { get; init => field = value.ToImmutableArray(); } = ImmutableArray<MailAlias>.Empty;

    public bool SortsByAlias { get; init; } = true;

    public bool CapitalizesAliasNames { get; init; } = true;

    public bool IsGroup => SortsByAlias && Aliases.Count > 0;
}

public sealed record MailAlias(string Address, string? Name = null);
