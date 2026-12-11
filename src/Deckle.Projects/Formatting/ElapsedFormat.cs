using System.Globalization;

namespace Deckle.Projects;

public static class ElapsedFormat
{
    public static string Running(TimeSpan elapsed)
    {
        long seconds = Math.Max(0, (long)elapsed.TotalSeconds);
        if (seconds < 60) return string.Create(CultureInfo.InvariantCulture, $"{seconds} s");

        long minutes = seconds / 60;
        if (minutes < 60) return string.Create(CultureInfo.InvariantCulture, $"{minutes} min {seconds % 60:00} s");

        return string.Create(CultureInfo.InvariantCulture, $"{minutes / 60} h {minutes % 60:00} min");
    }

    public static string Ago(TimeSpan elapsed)
    {
        long seconds = Math.Max(0, (long)elapsed.TotalSeconds);
        if (seconds < 60) return "just now";

        long minutes = seconds / 60;
        if (minutes < 60) return string.Create(CultureInfo.InvariantCulture, $"{minutes} min ago");

        long hours = minutes / 60;
        if (hours < 24) return string.Create(CultureInfo.InvariantCulture, $"{hours} h ago");

        long days = hours / 24;
        return string.Create(CultureInfo.InvariantCulture, $"{days} {(days == 1 ? "day" : "days")} ago");
    }
}
