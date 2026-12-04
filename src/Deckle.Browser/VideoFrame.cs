namespace Deckle.Browser;

// The name a saved video frame is offered under: the site's domain and the
// local time, so frames of one site sort together and two never share a name
// (no character a file name refuses: the time uses hyphens, not colons).
public static class VideoFrame
{
    /// <summary>The suggested file name, without its extension. The domain is left out when the page has none
    /// (<see cref="SiteName.Display"/> gives nothing for a blank page or a file).</summary>
    public static string FileName(Uri? page, DateTime local)
    {
        string time = local.ToString("yyyy-MM-dd HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture);
        string site = SiteName.Display(page);
        return site.Length > 0 ? $"{site} {time}" : time;
    }
}
