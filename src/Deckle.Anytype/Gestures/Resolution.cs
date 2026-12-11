using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Deckle.Anytype;

namespace Deckle.Anytype;

public sealed record Candidate(string Id, string Name, string TypeKey, string? Snippet);

public sealed class AmbiguousNameException : Exception
{
    public string Query { get; }
    public IReadOnlyList<Candidate> Candidates { get; }

    public AmbiguousNameException(string query, IReadOnlyList<Candidate> candidates)
        : base(BuildMessage(query, candidates))
    {
        Query = query;
        Candidates = candidates;
    }

    static string BuildMessage(string query, IReadOnlyList<Candidate> candidates)
    {
        var lines = candidates.Select(c =>
            $"  {c.Id}  {c.Name} ({c.TypeKey})");
        return $"« {query} » correspond à plusieurs objets — relance avec un id :\n"
             + string.Join("\n", lines);
    }
}

public sealed class InexactNameException : Exception
{
    public string Query { get; }
    public IReadOnlyList<Candidate> Candidates { get; }

    public InexactNameException(string query, IReadOnlyList<Candidate> candidates)
        : base(BuildMessage(query, candidates))
    {
        Query = query;
        Candidates = candidates;
    }

    static string BuildMessage(string query, IReadOnlyList<Candidate> candidates)
    {
        var lines = candidates.Select(c =>
            $"  {c.Id}  {c.Name} ({c.TypeKey})");
        return $"Aucun objet ne porte exactement le nom « {query} », et une écriture ne devine pas "
             + "un nom — relance avec l'id de l'objet voulu, parmi les plus proches :\n"
             + string.Join("\n", lines);
    }
}

public enum NameMatch
{
    Tolerant,
    Exact,
}

public sealed class NotFoundException : Exception
{
    public string Query { get; }

    public NotFoundException(string query)
        : base($"Aucun objet trouvé pour « {query} ».")
    {
        Query = query;
    }
}

public static partial class AnytypeObjectId
{
    [GeneratedRegex("^bafy[a-z2-7]+$")]
    private static partial Regex Shape();

    private const int MinLength = 40;

    public static bool Is(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        string candidate = value.Trim();
        return candidate.Length > MinLength && Shape().IsMatch(candidate);
    }

    public static string Require(string? value, string parameterName)
    {
        if (!Is(value))
            throw new ArgumentException(
                $"L’argument « {parameterName} » doit être un id Anytype stable (bafy…).",
                parameterName);
        return value!.Trim();
    }

    public static string Segment(string? value, string parameterName) =>
        Uri.EscapeDataString(Require(value, parameterName));

    public static string Escape(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.All(c => c == '.'))
            throw new ArgumentException(
                $"L’argument « {parameterName} » n’est pas utilisable dans une adresse de l’API.",
                parameterName);
        return Uri.EscapeDataString(value.Trim());
    }
}

public sealed class NameResolver(AnytypeApiClient api, AnytypeV2Client? v2 = null)
{
    const int CandidateLimit = 20;

    const int ExactPageSize = AnytypeV2Searcher.PageSize;
    const int ExactScanCeiling = AnytypeApiClient.SearchPageMax;

    readonly AnytypeApiClient _api = api;

    readonly AnytypeV2Searcher? _searcher = v2 is null ? null : new AnytypeV2Searcher(v2);
    readonly string? _v2SpaceId = v2?.SpaceId;

    public async Task<string> ResolveAsync(
        string selector, IReadOnlyList<string>? typeKeys, NameMatch match, CancellationToken ct = default)
        => await ResolveAsync(_api.SpaceId, selector, typeKeys, match, ct).ConfigureAwait(false);

    public async Task<string> ResolveAsync(
        string spaceId,
        string selector,
        IReadOnlyList<string>? typeKeys,
        NameMatch match,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        if (string.IsNullOrWhiteSpace(selector))
            throw new NotFoundException(selector ?? "");

        selector = selector.Trim();
        if (AnytypeObjectId.Is(selector)) return selector;

        var candidates = await SearchCandidatesAsync(spaceId, selector, typeKeys, match, ct);
        if (candidates.Count == 0) throw new NotFoundException(selector);

        var exact = candidates
            .Where(c => string.Equals(c.Name, selector, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (exact.Count == 1) return exact[0].Id;
        if (exact.Count > 1) throw new AmbiguousNameException(selector, exact);

        if (match == NameMatch.Exact)
            throw new InexactNameException(selector, candidates.Take(CandidateLimit).ToList());

        if (candidates.Count == 1) return candidates[0].Id;
        throw new AmbiguousNameException(selector, candidates);
    }

    async Task<List<Candidate>> SearchCandidatesAsync(
        string spaceId,
        string query,
        IReadOnlyList<string>? typeKeys,
        NameMatch match,
        CancellationToken ct)
    {
        int pageSize = match == NameMatch.Exact ? ExactPageSize : CandidateLimit;
        int ceiling = match == NameMatch.Exact ? ExactScanCeiling : 0;

        if (_searcher is not null && spaceId == _v2SpaceId && !TitledByBody(typeKeys))
            return await SearchCandidatesV2Async(query, typeKeys, pageSize, ceiling, ct);

        var result = new List<Candidate>();
        int offset = 0;
        do
        {
            var root = await _api.SearchAsync(spaceId, query, typeKeys, offset, pageSize, ct);
            int returned = 0;
            if (root["data"] is JsonArray data)
                foreach (var node in data)
                {
                    returned++;
                    if (node is not JsonObject obj) continue;
                    string id = obj["id"]?.GetValue<string>() ?? "";
                    if (id.Length == 0) continue;
                    result.Add(new Candidate(
                        id,
                        DisplayName(obj),
                        obj["type"]?["key"]?.GetValue<string>() ?? "",
                        obj["snippet"]?.GetValue<string>()));
                }

            bool hasMore = root["pagination"]?["has_more"]?.GetValue<bool>() ?? false;
            if (!hasMore || returned == 0) break;
            offset += returned;
        }
        while (offset < ceiling);
        return result;
    }

    static bool TitledByBody(IReadOnlyList<string>? typeKeys) =>
        typeKeys is { Count: > 0 }
        && typeKeys.Any(t => t is DevSpace.Types.Idea or DevSpace.Types.Report);

    async Task<List<Candidate>> SearchCandidatesV2Async(
        string query, IReadOnlyList<string>? typeKeys, int pageSize, int ceiling, CancellationToken ct)
    {
        IReadOnlyList<string?> types = typeKeys is { Count: > 0 } ? typeKeys : [null];

        var result = new List<Candidate>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? type in types)
        {
            int offset = 0;
            do
            {
                AnytypeV2SearchPage page = await _searcher!.SearchPageAsync(
                    new AnytypeV2SearchRequest { Type = type, Query = query }, offset, pageSize, ct);
                foreach (AnytypeV2SearchRow row in page.Rows)
                    if (seen.Add(row.Id))
                        result.Add(new Candidate(
                            row.Id,
                            row.Name.Length > 0 ? row.Name : "(sans titre)",
                            row.Type,
                            Snippet: null));

                if (!page.HasMore || page.Returned == 0) break;
                offset += page.Returned;
            }
            while (offset < ceiling);
        }
        return result;
    }
    static string DisplayName(JsonObject obj)
    {
        string? name = obj["name"]?.GetValue<string>();
        if (!string.IsNullOrEmpty(name)) return name;
        string? snippet = obj["snippet"]?.GetValue<string>();
        if (!string.IsNullOrEmpty(snippet))
        {
            int nl = snippet.IndexOf('\n');
            return nl >= 0 ? snippet[..nl] : snippet;
        }
        return "(sans titre)";
    }
}
