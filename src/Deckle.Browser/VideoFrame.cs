namespace Deckle.Browser;

public static class VideoFrame
{
    public static string FileName(Uri? page, DateTime local)
    {
        string time = local.ToString("yyyy-MM-dd HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture);
        string site = SiteName.Display(page);
        return site.Length > 0 ? $"{site} {time}" : time;
    }
}
