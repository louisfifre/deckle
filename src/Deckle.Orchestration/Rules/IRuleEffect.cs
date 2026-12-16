namespace Deckle.Orchestration;

public interface IRuleEffect
{
    string Name { get; }

    bool AppliesTo(AppEntry entry);

    Action? Apply(AppEntry entry);
}
