using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace Deckle.Catalog;

public sealed record DiagnosticsContribution(string Id, int Order, Func<DiagnosticsSource> Open);

public sealed record DiagnosticsSource(
    INotifyPropertyChanged Model,
    IReadOnlyList<SettingDescriptor> Settings,
    Action Load,
    Action TurnOff);

public static class DiagnosticsRegistry
{
    private static readonly object _gate = new();
    private static readonly List<DiagnosticsContribution> _contributions = new();

    public static IReadOnlyList<DiagnosticsContribution> Contributions
    {
        get { lock (_gate) return _contributions.OrderBy(c => c.Order).ToList(); }
    }

    public static void Register(DiagnosticsContribution contribution)
    {
        lock (_gate)
        {
            int existing = _contributions.FindIndex(c => c.Id == contribution.Id);
            if (existing >= 0) _contributions[existing] = contribution;
            else _contributions.Add(contribution);
        }
    }
}
