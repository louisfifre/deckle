using Deckle.Diagnostics;
using Deckle.Modules;
using Microsoft.UI.Xaml;

namespace Deckle.Contributions;

public sealed partial class ContributionHost
{
    private readonly IReadOnlyList<IContribution> _contributions;
    private readonly IContributionHostServices _services;
    private readonly Dictionary<string, WindowSlot> _slots = new(StringComparer.Ordinal);

    private bool _lastRecordingState;

    public ContributionHost(
        IReadOnlyList<IContribution> contributions,
        IContributionHostServices services,
        IEnumerable<string>? reservedWindowNames = null)
    {
        _contributions = contributions;
        _services = services;

        var reserved = new HashSet<string>(reservedWindowNames ?? [], StringComparer.Ordinal);
        ContributionValidation.Check(contributions, reserved);

        foreach (IContribution contribution in contributions)
        {
            foreach (ContributedWindow window in contribution.Windows)
                _slots.Add(window.Name, new WindowSlot(contribution, window));
            DeckleContributionsSource.Log.ContributionRegistered(
                contribution.Id, contribution.Windows.Count, contribution.SelfCheckWalks.Count);
        }
    }

    public IReadOnlyList<ModuleDescriptor> Descriptors =>
        _contributions.Select(c => c.Descriptor).OfType<ModuleDescriptor>().OrderBy(d => d.Order).ToList();

    public void Compose()
    {
        foreach (IContribution contribution in _contributions)
        {
            try
            {
                contribution.Compose(_services);
            }
            catch (Exception ex)
            {
                DeckleContributionsSource.Log.ComposeFailed(contribution.Id, ExceptionTypeName.Of(ex));
            }
        }
    }

    public IReadOnlyList<string> WindowNames =>
        _contributions.SelectMany(c => c.Windows).Select(w => w.Name).ToList();

    public IReadOnlyList<ContributedWalk> Walks =>
        _contributions.SelectMany(c => c.SelfCheckWalks).ToList();

    public IReadOnlyList<string> ViewsOf(string windowName) =>
        Walks.FirstOrDefault(w => w.WindowName == windowName)?.Views ?? [];

    private sealed class WindowSlot(IContribution owner, ContributedWindow definition)
    {
        public IContribution Owner { get; } = owner;
        public ContributedWindow Definition { get; } = definition;
        public Window? Open { get; set; }
    }
}
