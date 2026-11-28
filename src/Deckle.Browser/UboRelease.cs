using System.Text.Json;
using System.Text.RegularExpressions;

namespace Deckle.Browser;

/// <summary>Which of the four things a refresh of uBlock Origin's scriptlets came to.</summary>
public enum UboRefreshKind
{
    /// <summary>What is kept is the latest release (or it was checked less than four days ago).</summary>
    Current,
    /// <summary>A newer release was fetched and converted in place of the kept one.</summary>
    Refreshed,
    /// <summary>Nothing was kept; the pinned release was fetched and converted.</summary>
    First,
    /// <summary>Something failed; the last good conversion, if any, is untouched.</summary>
    Failed,
}

/// <summary>What a refresh did and the tag in force after it (empty when none is kept).</summary>
public readonly record struct UboRefreshOutcome(UboRefreshKind Kind, string Tag);

// ─── uBlock Origin's scriptlets follow its latest release ────────────────────
//
// Every four days the latest release tag is asked of GitHub (the browser's own
// request: no address a person visited is in it). A newer tag has its modules
// fetched from scriptlets.js, following each module's relative imports, into a
// fresh sibling folder; they are converted, and only then do they take the
// place of the kept ones. Anything that fails keeps the last good conversion.
public static class UboRelease
{
    /// <summary>The file, in the modules folder, that holds the tag the modules were fetched at.</summary>
    public const string TagFileName = "TAG";

    /// <summary>The file, in the Filters folder, whose age says when the latest tag was last asked.</summary>
    public const string CheckedFileName = "ubo-resources.checked";

    private const int MaxModules = 200;

    private static readonly Regex TagShape = new(@"^\d+(\.\d+){1,3}$", RegexOptions.CultureInvariant);

    private static readonly Regex FromImport = new(
        "\\b(?:import|export)\\b[^'\";]*?\\bfrom\\s*['\"]([^'\"]+)['\"]", RegexOptions.CultureInvariant);

    private static readonly Regex BareImport = new(
        "\\bimport\\s*['\"]([^'\"]+)['\"]", RegexOptions.CultureInvariant);

    /// <summary>The <c>tag_name</c> of a release's JSON, only when it is dotted numbers
    /// (it goes into an address and a file name); otherwise null.</summary>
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

    /// <summary>True when <paramref name="candidate"/> is a higher version than <paramref name="kept"/>.</summary>
    public static bool IsNewer(string candidate, string kept) =>
        Version.TryParse(candidate, out Version? a) && Version.TryParse(kept, out Version? b) && a > b;

    /// <summary>The modules, as paths relative to uBlock Origin's <c>src</c>, that a module imports
    /// by a relative specifier. A path that would leave <c>src</c> is dropped.</summary>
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

    /// <summary>Keeps uBlock Origin's converted scriptlets in <paramref name="folder"/> (the Filters
    /// folder) up to date. <paramref name="convert"/> turns a modules folder into the engine's
    /// resources (JSON), or null. <paramref name="listFailed"/> hears the name of a source that
    /// could not be fetched.</summary>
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

    // The tag the kept modules were fetched at, when a converted file of that tag exists too.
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

    // The entry and every module it reaches by relative imports, into the folder; the tag last.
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
