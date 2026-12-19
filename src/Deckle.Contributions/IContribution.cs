using Deckle.Modules;

namespace Deckle.Contributions;

// WinUI loads compiled XAML only from an assembly the host referenced at build (microsoft-ui-xaml#6299)
public interface IContribution
{
    string Id { get; }

    ModuleDescriptor? Descriptor { get; }

    IReadOnlyList<ContributedWindow> Windows { get; }

    IReadOnlyList<ContributedWalk> SelfCheckWalks { get; }

    void Compose(IContributionContext context);
}
