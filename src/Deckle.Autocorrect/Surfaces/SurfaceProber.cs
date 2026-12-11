using System.Diagnostics;
using Deckle.Core;

namespace Deckle.Autocorrect;

public sealed class SurfaceProber : ISurfaceProber
{
    public FocusedSurface Probe()
    {
        if (!UIAutomation.TryDescribeFocusedElement(
                out bool isPassword, out bool isTextEditable, out int processId, out string probe))
            return FocusedSurface.Unknown with { Probe = probe };

        string process = string.Empty;
        if (processId > 0)
        {
            try { process = Process.GetProcessById(processId).ProcessName; }
            catch { }
        }

        return new FocusedSurface(process, isPassword, isTextEditable, probe);
    }
}
