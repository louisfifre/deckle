namespace Deckle.Hud;

internal static class ChronoDigits
{
    internal readonly record struct Decomposed(int Minutes, int Seconds, int Centiseconds);

    internal static Decomposed Decompose(TimeSpan elapsed, int capSeconds = 0)
    {
        if (capSeconds > 0 && elapsed.TotalSeconds > capSeconds)
            elapsed = TimeSpan.FromSeconds(capSeconds);

        int totalMin = (int)elapsed.TotalMinutes;
        return new Decomposed(
            Minutes:      totalMin % 100,
            Seconds:      elapsed.Seconds,
            Centiseconds: elapsed.Milliseconds / 10);
    }
}
