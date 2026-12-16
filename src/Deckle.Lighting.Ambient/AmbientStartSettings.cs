namespace Deckle.Lighting.Ambient;

public readonly record struct AmbientStartSettings(
    string? SelectedMonitorDeviceName)
{
    public static AmbientStartSettings From(AmbientSettings settings)
        => new(settings.SelectedMonitorDeviceName);

    public string ChangedSettings(AmbientStartSettings other)
    {
        var changed = new List<string>(1);
        if (!string.Equals(SelectedMonitorDeviceName, other.SelectedMonitorDeviceName, StringComparison.Ordinal))
            changed.Add(nameof(AmbientSettings.SelectedMonitorDeviceName));
        return string.Join(",", changed);
    }
}
