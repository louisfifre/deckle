using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Hud;

public sealed partial class HudChrono
{
    public static System.Func<int> MaxRecordingDurationSecondsProvider { get; set; }
        = () => int.MaxValue;

    private readonly Stopwatch _stopwatch = new();

    private int _lastMin = -1;
    private int _lastSec = -1;
    private int _lastCs  = -1;

    public void ResetClock()
    {
        _stopwatch.Reset();
        ClearDigitDisplay();
    }

    public void StartClock()
    {
        ClearDigitDisplay();
        _stopwatch.Restart();
        UpdateClock();
        HookRendering();
    }

    public void StopClock()
    {
        _stopwatch.Stop();
        UpdateClock();
    }

    private void ClearDigitDisplay()
    {
        _lastMin = _lastSec = _lastCs = -1;
        ClearDigitHeat();
        ResetDigitTexts();
    }

    private void ResetDigitTexts()
    {
        Min1.Text = Min2.Text = "0";
        Sec1.Text = Sec2.Text = "0";
        Cs1.Text  = Cs2.Text  = "0";
        DotA.Text = DotB.Text = ".";
        Min1Accent.Text = Min2Accent.Text = "0";
        Sec1Accent.Text = Sec2Accent.Text = "0";
        Cs1Accent.Text  = Cs2Accent.Text  = "0";
    }

    private void WriteDigit(int index, string newText, TextBlock primary, TextBlock accent)
    {
        if (primary.Text == newText) return;
        primary.Text = newText;
        accent.Text  = newText;
        accent.Opacity  = 1;
        primary.Opacity = 0;
    }

    private void UpdateClock()
    {
        int capSec = MaxRecordingDurationSecondsProvider();
        var d = ChronoDigits.Decompose(_stopwatch.Elapsed, capSec);
        int min = d.Minutes;
        int sec = d.Seconds;
        int cs  = d.Centiseconds;

        if (min != _lastMin)
        {
            int d1 = min / 10, d2 = min % 10;
            WriteDigit(0, d1.ToString(), Min1, Min1Accent);
            WriteDigit(1, d2.ToString(), Min2, Min2Accent);
            _lastMin = min;
        }
        if (sec != _lastSec)
        {
            int d1 = sec / 10, d2 = sec % 10;
            WriteDigit(2, d1.ToString(), Sec1, Sec1Accent);
            WriteDigit(3, d2.ToString(), Sec2, Sec2Accent);
            _lastSec = sec;
        }
        if (cs != _lastCs)
        {
            int d1 = cs / 10, d2 = cs % 10;
            WriteDigit(4, d1.ToString(), Cs1, Cs1Accent);
            WriteDigit(5, d2.ToString(), Cs2, Cs2Accent);
            _lastCs = cs;
        }
    }
}
