using static Deckle.Contributions.DeckleContributionsSource;

namespace Deckle.Contributions;

public sealed partial class ContributionHost
{
    public IReadOnlyList<ContributionTrayEntry> TrayEntries(bool forDeveloperMenu = false)
    {
        var entries = new List<ContributionTrayEntry>();
        foreach (IContribution contribution in _contributions)
        {
            foreach (ContributedWindow window in contribution.Windows)
            {
                if (window.TrayLabelKey is null) continue;
                string? refusal = Refusal(window.Name);
                if (refusal is not null
                    && !(forDeveloperMenu && refusal == WindowRefusals.DeveloperModeOff))
                    continue;

                string name = window.Name;
                entries.Add(new ContributionTrayEntry(name, window.TrayLabelKey, () => Open(name)));
            }
        }
        return entries;
    }
}
