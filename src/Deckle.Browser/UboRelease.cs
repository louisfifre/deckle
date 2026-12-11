using System.Text.Json;
using System.Text.RegularExpressions;

namespace Deckle.Browser;

public enum UboRefreshKind
{
    Current,
    Refreshed,
    First,
    Failed,
}

public readonly record struct UboRefreshOutcome(UboRefreshKind Kind, string Tag);

public static class UboRelease
{
    public const string TagFileName = "TAG";

    public const string CheckedFileName = "ubo-resources.checked";

    private const int MaxModules = 200;

    private static readonly Regex TagShape = new(@"^\d+(\.\d+){1,3}$", RegexOptions.CultureInvariant);

    private static readonly Regex FromImport = new(
        "\\b(?:import|export)\\b[^'\";]*?\\bfrom\\s*['\"]([^'\"]+)['\"]", RegexOptions.CultureInvariant);

    private static readonly Regex BareImport = new(
        "\\bimport\\s*['\"]([^'\"]+)['\"]", RegexOptions.CultureInvariant);

    public static string? ParseLatestTag(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            if (!document.RootElement.TryGetProperty("tag_name", out JsonElement name)
                || name.ValueKind != JsonValueKind.String) return null;
            string? tag = name.GetString();
            return tag is not null && TagShape.IsMatch(tag) ? tag : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static bool IsNewer(string candidate, string kept) =>
        Version.TryParse(candidate, out Version? a) && Version.TryParse(kept, out Version? b) && a > b;

    public static IReadOnlyList<string> RelativeImports(string moduleText, string modulePath)
    {
        var found = new List<string>();
        string[] directory = modulePath.Replace('\\', '/').Split('/')[..^1];
        foreach (Match m in FromImport.Matches(moduleText).Concat(BareImport.Matches(moduleText)))
        {
            string specifier = m.Groups[1].Value;
            if (!specifier.StartsWith("./", StringComparison.Ordinal) && !specifier.StartsWith("../", StringComparison.Ordinal)) continue;
            var parts = new List<string>(directory);
            bool inside = true;
            foreach (string part in specifier.Split('/'))
            {
                if (part is "" or ".") continue;
                if (part == "..")
                {
                    if (parts.Count == 0) { inside = false; break; }
                    parts.RemoveAt(parts.Count - 1);
                }
                else parts.Add(part);
            }
            if (!inside || parts.Count == 0) continue;
            string path = string.Join('/', parts);
            if (!found.Contains(path)) found.Add(path);
        }
        return found;
    }

    public static async Task<UboRefreshOutcome> RefreshAsync(
        HttpClient http, string folder, DateTimeOffset now,
        Func<string, Task<string?>> convert, CancellationToken token, Action<string>? listFailed = null)
    {
        string modules = Path.Combine(folder, FilterLists.UboFolderName);
        string fresh = modules + ".new";
        string marker = Path.Combine(folder, CheckedFileName);
        string? kept = KeptTag(folder, modules);
        try
        {
            bool first = kept is null;
            string target;
            if (first) target = FilterLists.UboTag;
            else
            {
                if (File.Exists(marker) && !FilterLists.IsStale(File.GetLastWriteTimeUtc(marker), now))
                    return new(UboRefreshKind.Current, kept!);
                string? latest = await LatestTagAsync(http, token);
                if (latest is null) return new(UboRefreshKind.Failed, kept!);
                if (!IsNewer(latest, kept!))
                {
                    Touch(marker, now);
                    return new(UboRefreshKind.Current, kept!);
                }
                target = latest;
            }

            DeleteQuietly(fresh);
            Directory.CreateDirectory(fresh);
            bool stored = await FetchModulesAsync(http, fresh, target, listFailed, token)
                && await ConvertAndKeepAsync(target);
            if (!stored)
            {
                DeleteQuietly(fresh);
                return new(UboRefreshKind.Failed, kept ?? "");
            }
            Touch(marker, now);
            return new(first ? UboRefreshKind.First : UboRefreshKind.Refreshed, target);
        }
        catch (Exception ex) when ((ex is HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException) && !token.IsCancellationRequested)
        {
            DeleteQuietly(fresh);
            return new(UboRefreshKind.Failed, kept ?? "");
        }

        async Task<bool> ConvertAndKeepAsync(string tag)
        {
            string? json = await convert(fresh);
            if (json is null || json.Length <= 2) return false;
            string converted = Path.Combine(folder, FilterLists.UboConvertedFileName(tag));
            string temporary = converted + ".tmp";
            await File.WriteAllTextAsync(temporary, json, token);
            File.Move(temporary, converted, overwrite: true);
            string old = modules + ".old";
            DeleteQuietly(old);
            if (Directory.Exists(modules)) Directory.Move(modules, old);
            Directory.Move(fresh, modules);
            DeleteQuietly(old);
            foreach (string other in Directory.EnumerateFiles(folder, "ubo-resources-*.json"))
                if (!string.Equals(Path.GetFileName(other), Path.GetFileName(converted), StringComparison.OrdinalIgnoreCase))
                    File.Delete(other);
            return true;
        }
    }

    private static string? KeptTag(string folder, string modules)
    {
        string file = Path.Combine(modules, TagFileName);
        if (!File.Exists(file)) return null;
        string tag = File.ReadAllText(file).Trim();
        if (!TagShape.IsMatch(tag)) return null;
        string converted = Path.Combine(folder, FilterLists.UboConvertedFileName(tag));
        return File.Exists(converted) && new FileInfo(converted).Length > 2 ? tag : null;
    }

    private static async Task<string?> LatestTagAsync(HttpClient http, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, FilterLists.UboLatestRelease);
        request.Headers.UserAgent.ParseAdd("DeckleBrowser");
        using HttpResponseMessage response = await http.SendAsync(request, token);
        if (!response.IsSuccessStatusCode) return null;
        return ParseLatestTag(await response.Content.ReadAsStringAsync(token));
    }

    private static async Task<bool> FetchModulesAsync(
        HttpClient http, string into, string tag, Action<string>? listFailed, CancellationToken token)
    {
        var queue = new Queue<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { FilterLists.UboEntry };
        queue.Enqueue(FilterLists.UboEntry);
        while (queue.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            string file = queue.Dequeue();
            string path = Path.Combine(into, file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var source = new FilterLists.Source("uBlock scriptlets", FilterLists.UboAddress(file, tag), file);
            if (!await FilterDownload.FetchAsync(http, source, path, listFailed, token)) return false;
            foreach (string import in RelativeImports(await File.ReadAllTextAsync(path, token), file))
                if (seen.Add(import))
                {
                    if (seen.Count > MaxModules) return false;
                    queue.Enqueue(import);
                }
        }
        await File.WriteAllTextAsync(Path.Combine(into, TagFileName), tag, token);
        return true;
    }

    private static void Touch(string marker, DateTimeOffset now)
    {
        File.WriteAllText(marker, "");
        File.SetLastWriteTimeUtc(marker, now.UtcDateTime);
    }

    private static void DeleteQuietly(string folder)
    {
        try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
