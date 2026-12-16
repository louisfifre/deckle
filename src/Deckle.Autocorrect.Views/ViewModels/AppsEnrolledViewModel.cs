using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Deckle.Autocorrect.Views;

public sealed partial class AppsEnrolledViewModel : ObservableObject
{
    [ObservableProperty]
    public partial bool Enabled { get; set; }

    public ObservableCollection<AutocorrectAppRow> Apps { get; } = new();

    public AppsEnrolledViewModel() => Load();

    public void Load()
    {
        var settings = AutocorrectSettingsService.Instance.Current;

        Enabled = settings.Enabled;

        Apps.Clear();
        foreach (var entry in settings.Apps
                     .OrderBy(kv => Humanize(kv.Key), StringComparer.CurrentCultureIgnoreCase))
        {
            Apps.Add(new AutocorrectAppRow(
                entry.Key, Humanize(entry.Key), entry.Value, OnRowToggled, OnRowForgotten));
        }
    }

    private static void OnRowToggled(AutocorrectAppRow row, bool enabled)
        => AutocorrectSettingsService.Instance.SetDecision(row.ProcessName, enabled);

    private void OnRowForgotten(AutocorrectAppRow row)
    {
        AutocorrectSettingsService.Instance.RemoveDecision(row.ProcessName);
        Apps.Remove(row);
    }

    private static string Humanize(string process)
    {
        if (string.IsNullOrWhiteSpace(process)) return process;
        return char.ToUpper(process[0], CultureInfo.CurrentCulture) + process[1..];
    }
}
