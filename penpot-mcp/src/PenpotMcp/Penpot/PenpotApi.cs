using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace PenpotMcp.Penpot;

public sealed record ProjectInfo(Guid Id, string Name, Guid TeamId);

public sealed record FileInfo(Guid Id, string Name, Guid ProjectId, bool IsShared);

public sealed record PageInfo(Guid Id, string Name);

public sealed class PenpotApiException : Exception
{
    public int Status { get; }
    public string? Type { get; }
    public string? Code { get; }
    public string? Hint { get; }

    public PenpotApiException(string command, int status, string? type, string? code, string? hint)
        : base($"Penpot refused the change ({command}: {status} {type}/{code} {hint}): tell the person, with this line.")
    {
        Status = status;
        Type = type;
        Code = code;
        Hint = hint;
    }
}

public sealed class PenpotFile
{
    private readonly Dictionary<Guid, Dictionary<Guid, JsonObject>> _objectsByPage;

    public Guid Id { get; }
    public string Name { get; }
    public Guid ProjectId { get; }
    public long Revn { get; }
    public long Vern { get; }
    public IReadOnlyList<PageInfo> Pages { get; }
    /// <summary>The raw data.components of the file, as returned by get-file.</summary>
    public JsonObject Components { get; }

    private PenpotFile(Guid id, string name, Guid projectId, long revn, long vern,
        IReadOnlyList<PageInfo> pages, Dictionary<Guid, Dictionary<Guid, JsonObject>> objectsByPage, JsonObject components)
    {
        Id = id; Name = name; ProjectId = projectId; Revn = revn; Vern = vern;
        Pages = pages; _objectsByPage = objectsByPage; Components = components;
    }

    /// <summary>The raw shape objects of a page, as returned by get-file.</summary>
    public IReadOnlyDictionary<Guid, JsonObject> Objects(Guid pageId) =>
        _objectsByPage.TryGetValue(pageId, out var objects)
            ? objects
            : throw new KeyNotFoundException($"« {Name} » has no such page any more: call find_designs again.");

    public static PenpotFile From(JsonNode? node)
    {
        var file = node as JsonObject ?? throw new InvalidOperationException("get-file answered no object.");
        var data = file["data"] as JsonObject ?? throw new InvalidOperationException("get-file answered no data.");
        var order = data["pages"] as JsonArray ?? new JsonArray();
        var index = data["pagesIndex"] as JsonObject ?? new JsonObject();
        var pages = new List<PageInfo>();
        var objectsByPage = new Dictionary<Guid, Dictionary<Guid, JsonObject>>();
        foreach (var idNode in order)
        {
            var pageId = Guid.Parse(idNode!.GetValue<string>());
            var page = index[pageId.ToString()] as JsonObject;
            pages.Add(new PageInfo(pageId, page?["name"]?.GetValue<string>() ?? ""));
            var objects = new Dictionary<Guid, JsonObject>();
            if (page?["objects"] is JsonObject raw)
            {
                foreach (var (key, value) in raw)
                {
                    if (value is JsonObject shape) objects[Guid.Parse(key)] = shape;
                }
            }
            objectsByPage[pageId] = objects;
        }
        return new PenpotFile(
            Guid.Parse(file["id"]!.GetValue<string>()),
            file["name"]?.GetValue<string>() ?? "",
            Guid.Parse(file["projectId"]!.GetValue<string>()),
            file["revn"]?.GetValue<long>() ?? 0,
            file["vern"]?.GetValue<long>() ?? 0,
            pages,
            objectsByPage,
            data["components"] as JsonObject ?? new JsonObject());
    }
}

public sealed class PenpotApi
{
    private readonly HttpClient _http;
    private readonly string _token;
    private readonly Guid _sessionId = Guid.NewGuid();

    public PenpotApi(HttpClient http, string token)
    {
        _http = http;
        _token = token;
    }

    public Task<JsonNode?> CallAsync(string command, JsonObject body, CancellationToken ct = default) =>
        SendAsync(command, body.ToJsonString(), "application/json", ct);

    private async Task<JsonNode?> SendAsync(string command, string content, string mediaType, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/main/methods/{command}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Token", _token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new StringContent(content, Encoding.UTF8, mediaType);

        using var response = await _http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        var status = (int)response.StatusCode;
        if (status >= 400)
        {
            string? type = null, code = null, hint = null;
            try
            {
                if (JsonNode.Parse(text) is JsonObject error)
                {
                    type = error["type"]?.ToString();
                    code = error["code"]?.ToString();
                    hint = error["hint"]?.ToString();
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // the error body is not JSON: only the status is known
            }
            throw new PenpotApiException(command, status, type, code, hint);
        }
        return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
    }

    public async Task<IReadOnlyList<ProjectInfo>> GetAllProjectsAsync(CancellationToken ct = default)
    {
        var reply = await CallAsync("get-all-projects", new JsonObject(), ct) as JsonArray ?? new JsonArray();
        return reply.Select(p => new ProjectInfo(
            Guid.Parse(p!["id"]!.GetValue<string>()),
            p["name"]?.GetValue<string>() ?? "",
            Guid.Parse(p["teamId"]!.GetValue<string>()))).ToList();
    }

    public async Task<IReadOnlyList<FileInfo>> GetProjectFilesAsync(Guid projectId, CancellationToken ct = default)
    {
        var reply = await CallAsync("get-project-files", new JsonObject { ["projectId"] = projectId.ToString() }, ct)
            as JsonArray ?? new JsonArray();
        return reply.Select(f => new FileInfo(
            Guid.Parse(f!["id"]!.GetValue<string>()),
            f["name"]?.GetValue<string>() ?? "",
            Guid.Parse(f["projectId"]?.GetValue<string>() ?? projectId.ToString()),
            f["isShared"]?.GetValue<bool>() ?? false)).ToList();
    }

    public async Task<PenpotFile> GetFileAsync(Guid fileId, CancellationToken ct = default) =>
        PenpotFile.From(await CallAsync("get-file", new JsonObject { ["id"] = fileId.ToString() }, ct));

    public async Task<PenpotFile> CreateFileAsync(Guid projectId, string name, CancellationToken ct = default) =>
        PenpotFile.From(await CallAsync("create-file",
            new JsonObject { ["name"] = PlainText.Of(name), ["projectId"] = projectId.ToString() }, ct));

    public async Task LinkFileToLibraryAsync(Guid fileId, Guid libraryId, CancellationToken ct = default) =>
        await CallAsync("link-file-to-library",
            new JsonObject { ["fileId"] = fileId.ToString(), ["libraryId"] = libraryId.ToString() }, ct);

    /// <summary>
    /// Sends the changes on the revn/vern of the given read; callers re-read the file afterwards.
    /// Every text in them goes through PlainText first: no long dash reaches Penpot.
    /// </summary>
    public async Task UpdateFileAsync(PenpotFile file, IReadOnlyList<JsonObject> changes, CancellationToken ct = default)
    {
        var array = new JsonArray();
        foreach (var change in changes) array.Add(PlainText.Within(change.DeepClone()));
        var body = new JsonObject
        {
            ["id"] = file.Id.ToString(),
            ["sessionId"] = _sessionId.ToString(),
            ["revn"] = file.Revn,
            ["vern"] = file.Vern,
            ["changes"] = array,
        };
        // Transit, not JSON: see Transit for why.
        await SendAsync("update-file", Transit.Encode(body)!.ToJsonString(), "application/transit+json", ct);
    }
}
