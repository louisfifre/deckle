namespace Deckle.Browser;

// One filter source fetched and kept on disk. Shared by the lists and by uBlock
// Origin's modules, so that a failed fetch is told the same way for both.
public static class FilterDownload
{
    /// <summary>One source, fetched and written atomically (a temporary file beside it, then
    /// moved over the old copy). A source that cannot be fetched is named to
    /// <paramref name="failed"/> and left as it was; false is returned.</summary>
    public static async Task<bool> FetchAsync(
        HttpClient http, FilterLists.Source source, string path, Action<string>? failed, CancellationToken token)
    {
        string temporary = path + ".tmp";
        try
        {
            using HttpResponseMessage response = await http.GetAsync(source.Address, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            await using (Stream body = await response.Content.ReadAsStreamAsync(token))
            await using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                await body.CopyToAsync(file, token);
            if (new FileInfo(temporary).Length == 0) throw new IOException("empty list");
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when ((ex is HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException) && !token.IsCancellationRequested)
        {
            failed?.Invoke(source.Name);
            try { File.Delete(temporary); } catch (IOException) { }
            return false;
        }
    }
}
