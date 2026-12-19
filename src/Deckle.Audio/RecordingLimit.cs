namespace Deckle.Audio;

public static class RecordingLimit
{
    public const int MinMinutes = 1;
    public const int MaxMinutes = 120;

    public const int DefaultMinutes = 30;

    public static bool IsLimited(int seconds) => seconds > 0;

    public static int MinutesToShow(int seconds, int rememberedMinutes) =>
        Clamp(seconds > 0 ? (int)Math.Round(seconds / 60.0) : rememberedMinutes);

    public static int SecondsFor(int minutes) => Clamp(minutes) * 60;

    public static int Clamp(int minutes) => Math.Clamp(minutes, MinMinutes, MaxMinutes);
}
