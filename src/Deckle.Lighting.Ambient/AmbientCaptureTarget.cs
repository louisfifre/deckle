using Deckle.Vision;

namespace Deckle.Lighting.Ambient;

internal static class AmbientCaptureTarget
{
    public static CaptureMonitor? Resolve(IReadOnlyList<CaptureMonitor> monitors, string? selectedDeviceName)
    {
        if (!string.IsNullOrEmpty(selectedDeviceName))
        {
            foreach (var monitor in monitors)
            {
                if (string.Equals(monitor.DeviceName, selectedDeviceName, StringComparison.Ordinal))
                    return monitor;
            }
        }

        foreach (var monitor in monitors)
        {
            if (monitor.IsPrimary) return monitor;
        }

        return monitors.Count > 0 ? monitors[0] : null;
    }
}
