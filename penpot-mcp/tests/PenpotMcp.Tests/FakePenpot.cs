using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;
using PenpotMcp.Work;

namespace PenpotMcp.Tests;

/// <summary>
/// An in-memory Penpot behind the HttpMessageHandler seam. It applies update-file changes
/// (add-page, mod-page, mov-page, add-obj, add-component, mod-obj set; a null val removes the key) and rejects any del-* change with 400.
/// </summary>
public sealed class FakePenpot : HttpMessageHandler
{
    public sealed class FakePage
    {
        public Guid Id { get; init; }
        public string Name { get; set; } = "";
        public Dictionary<Guid, JsonObject> Objects { get; } = new();
    }

    public sealed class FakeFile
    {
        public Guid Id { get; init; }
        public string Name { get; set; } = "";
        public Guid ProjectId { get; init; }
        public bool IsShared { get; set; }
        public long Revn { get; set; }
        public List<FakePage> Pages { get; } = [];
        public List<Guid> Libraries { get; } = [];
        public Dictionary<Guid, JsonObject> Components { get; } = new();
    }

    public Dictionary<Guid, (string Name, Guid TeamId)> Projects { get; } = new();
    public Dictionary<Guid, FakeFile> Files { get; } = new();
    public List<string> Commands { get; } = [];
    public List<string?> Authorizations { get; } = [];
    public List<JsonObject> AllChanges { get; } = [];
    public List<JsonObject> Fonts { get; } = [];
    public int UpdateCount => Commands.Count(c => c == "update-file");

    public PenpotApi Api(HttpMessageHandler? downloads = null) =>
        new(new HttpClient(this) { BaseAddress = new Uri("http://penpot.test/") }, "token", downloads is null ? null : new HttpClient(downloads));

    /// <summary>The images Penpot can fetch by address, with the size and type it reads from them.</summary>
    public Dictionary<string, (int Width, int Height, string MediaType)> Fetchable { get; } = new();
    public List<(string Name, string MediaType, byte[] Bytes)> Uploads { get; } = [];
    public List<string> FetchedUrls { get; } = [];
    public Dictionary<Guid, (byte[] Bytes, string MediaType)> Served { get; } = new();

    /// <summary>An image shape of a page, and the bytes Penpot serves for its media object.</summary>
    public Guid AddImage(FakePage page, string name, Rect rect, Guid parent, byte[] bytes, string mediaType)
    {
        var media = Guid.NewGuid();
        Served[media] = (bytes, mediaType);
        ApplyAddObj(page, Shapes.Image(Guid.NewGuid(), page.Id, parent, name, rect, media, 320, 200, mediaType, null, null));
        return media;
    }

    public Guid AddProject(string name)
    {
        var id = Guid.NewGuid();
        Projects[id] = (name, Guid.NewGuid());
        return id;
    }

    public FakeFile AddFile(Guid projectId, string name, bool shared = false)
    {
        var file = new FakeFile { Id = Guid.NewGuid(), Name = name, ProjectId = projectId, IsShared = shared };
        Files[file.Id] = file;
        return file;
    }

    public FakePage AddPage(FakeFile file, string name)
    {
        var page = new FakePage { Id = Guid.NewGuid(), Name = name };
        page.Objects[Shapes.Root] = RootFrame();
        file.Pages.Add(page);
        return page;
    }

    /// <summary>A file with the six section pages in the plan's order (cover first).</summary>
    public FakeFile AddApplication(Guid projectId, string name)
    {
        var file = AddFile(projectId, name);
        foreach (var n in new[]
                 {
                     PageNames.Cover, PageNames.Separator, PageNames.References, PageNames.Separator,
                     PageNames.WorkInProgress, PageNames.Separator, PageNames.Archives,
                 })
            AddPage(file, n);
        return file;
    }

    /// <summary>Inserts a page just after the page of that name.</summary>
    public FakePage AddPageAfter(FakeFile file, string after, string name)
    {
        var page = AddPage(file, name);
        file.Pages.Remove(page);
        file.Pages.Insert(file.Pages.FindIndex(p => p.Name == after) + 1, page);
        return page;
    }

    public Guid AddBoard(FakeFile file, FakePage page, string name, Rect rect, Guid? parent = null)
    {
        var id = Guid.NewGuid();
        ApplyAddObj(page, Shapes.Board(id, page.Id, parent ?? Shapes.Root, name, rect, "#FFFFFF"));
        return id;
    }

    public Guid AddRectangle(FakePage page, string name, Rect rect, Guid parent)
    {
        var id = Guid.NewGuid();
        ApplyAddObj(page, Shapes.Rectangle(id, page.Id, parent, name, rect, "#FF0000"));
        return id;
    }

    public Guid AddFont(string family, int weight)
    {
        var fontId = Guid.NewGuid();
        Fonts.Add(new JsonObject
        {
            ["id"] = Guid.NewGuid().ToString(), ["fontId"] = fontId.ToString(), ["fontFamily"] = family,
            ["fontWeight"] = weight, ["fontStyle"] = "normal", ["teamId"] = Guid.NewGuid().ToString(),
        });
        return fontId;
    }

    /// <summary>A component of a library file: its main instance is a board on a page of that file.</summary>
    public void AddComponent(FakeFile library, string name, Rect rect)
    {
        library.IsShared = true;
        var page = library.Pages.FirstOrDefault() ?? AddPage(library, "Page 1");
        var main = AddBoard(library, page, name, rect);
        var id = Guid.NewGuid();
        library.Components[id] = new JsonObject
        {
            ["id"] = id.ToString(), ["name"] = name,
            ["mainInstanceId"] = main.ToString(), ["mainInstancePage"] = page.Id.ToString(),
        };
    }

    /// <summary>A text inside the main instance of a component made by AddComponent.</summary>
    public void AddTextToComponent(FakeFile library, string component, string name, string text, Rect rect)
    {
        var c = library.Components.Values.Single(v => v["name"]!.GetValue<string>() == component);
        var page = library.Pages.Single(p => p.Id == Guid.Parse(c["mainInstancePage"]!.GetValue<string>()));
        ApplyAddObj(page, Shapes.Text(Guid.NewGuid(), page.Id, Guid.Parse(c["mainInstanceId"]!.GetValue<string>()), name, rect, text, 14));
    }

    /// <summary>A board of a component's main instance that is itself an instance of another component, with a text inside it.</summary>
    public void AddNestedInstance(FakeFile library, string component, string name, Rect rect, string textName, string text, Rect textRect)
    {
        var c = library.Components.Values.Single(v => v["name"]!.GetValue<string>() == component);
        var page = library.Pages.Single(p => p.Id == Guid.Parse(c["mainInstancePage"]!.GetValue<string>()));
        var main = Guid.Parse(c["mainInstanceId"]!.GetValue<string>());
        var nested = AddBoard(library, page, name, rect, main);
        page.Objects[nested]["componentId"] = Guid.NewGuid().ToString();
        page.Objects[nested]["componentFile"] = library.Id.ToString();
        page.Objects[nested]["shapeRef"] = Guid.NewGuid().ToString();
        ApplyAddObj(page, Shapes.Text(Guid.NewGuid(), page.Id, nested, textName, textRect, text, 14));
    }

    public IReadOnlyList<string> PageList(FakeFile file) => file.Pages.Select(p => p.Name).ToList();

    public FakeFile FileNamed(string name) => Files.Values.Single(f => f.Name == name);

    public FakePage PageNamed(FakeFile file, string name) => file.Pages.Single(p => p.Name == name);

    public IEnumerable<string> ObjectNames(FakePage page) =>
        page.Objects.Where(kv => kv.Key != Shapes.Root).Select(kv => kv.Value["name"]!.GetValue<string>());

    private static JsonObject RootFrame() => new()
    {
        ["id"] = Shapes.Root.ToString(), ["type"] = "frame", ["name"] = "Root Frame",
        ["x"] = 0, ["y"] = 0, ["width"] = 0.01, ["height"] = 0.01, ["shapes"] = new JsonArray(),
    };

    private static void ApplyAddObj(FakePage page, JsonObject change)
    {
        var obj = (JsonObject)change["obj"]!.DeepClone();
        var id = Guid.Parse(obj["id"]!.GetValue<string>());
        page.Objects[id] = obj;
        var parentId = Guid.Parse(change["parentId"]!.GetValue<string>());
        if (page.Objects.TryGetValue(parentId, out var parent))
        {
            parent["shapes"] = InsertAtIndex(parent["shapes"] as JsonArray, change["index"]?.GetValue<int>(), id.ToString());
        }
    }

    private static JsonArray InsertAtIndex(JsonArray? shapes, int? index, string id)
    {
        var list = (shapes ?? []).Select(s => s!.GetValue<string>()).ToList();
        var at = index ?? list.Count;
        var before = list.Take(at).Where(s => s != id);
        var after = list.Skip(at).Where(s => s != id);
        return new JsonArray(before.Append(id).Concat(after).Select(s => (JsonNode)JsonValue.Create(s)!).ToArray());
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.StartsWith("/assets/by-file-media-id/", StringComparison.Ordinal))
        {
            Commands.Add("asset");
            Authorizations.Add(request.Headers.Authorization?.ToString());
            var id = path["/assets/by-file-media-id/".Length..].Split('/')[0];
            if (!Guid.TryParse(id, out var media) || !Served.TryGetValue(media, out var found))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new ByteArrayContent(found.Bytes) { Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(found.MediaType) } } });
        }
        var command = request.RequestUri!.Segments[^1];
        Commands.Add(command);
        Authorizations.Add(request.Headers.Authorization?.ToString());
        JsonObject body;
        if (request.Content is MultipartFormDataContent form)
        {
            body = new JsonObject();
            foreach (var part in form)
            {
                var field = part.Headers.ContentDisposition!.Name!.Trim('"');
                if (field == "content")
                    Uploads.Add((body["name"]?.GetValue<string>() ?? "", part.Headers.ContentType!.MediaType!, part.ReadAsByteArrayAsync(ct).GetAwaiter().GetResult()));
                else body[field] = part.ReadAsStringAsync(ct).GetAwaiter().GetResult();
            }
        }
        else
        {
            var text = request.Content?.ReadAsStringAsync(ct).GetAwaiter().GetResult() ?? "{}";
            body = request.Content?.Headers.ContentType?.MediaType == "application/transit+json"
                ? TransitBody.Parse(text)
                : JsonNode.Parse(text)!.AsObject();
        }
        try
        {
            var reply = Handle(command, body);
            return Task.FromResult(Json(HttpStatusCode.OK, reply?.ToJsonString() ?? ""));
        }
        catch (FakeError e)
        {
            return Task.FromResult(Json((HttpStatusCode)e.Status,
                new JsonObject { ["type"] = "validation", ["code"] = e.Code, ["hint"] = e.Message }.ToJsonString()));
        }
    }

    private sealed class FakeError(int status, string code, string message) : Exception(message)
    {
        public int Status { get; } = status;
        public string Code { get; } = code;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string text) =>
        new(status) { Content = new StringContent(text, Encoding.UTF8, "application/json") };

    private JsonNode? Handle(string command, JsonObject body)
    {
        switch (command)
        {
            case "get-all-projects":
                return new JsonArray(Projects.Select(p => (JsonNode)new JsonObject
                {
                    ["id"] = p.Key.ToString(), ["name"] = p.Value.Name, ["teamId"] = p.Value.TeamId.ToString(),
                }).ToArray());
            case "get-project-files":
            {
                var projectId = Guid.Parse(body["projectId"]!.GetValue<string>());
                return new JsonArray(Files.Values.Where(f => f.ProjectId == projectId).Select(f => (JsonNode)new JsonObject
                {
                    ["id"] = f.Id.ToString(), ["name"] = f.Name, ["revn"] = f.Revn, ["vern"] = 0,
                    ["isShared"] = f.IsShared, ["projectId"] = f.ProjectId.ToString(),
                }).ToArray());
            }
            case "get-file":
                return Render(File(body["id"]!));
            case "get-file-libraries":
                return new JsonArray(File(body["fileId"]!).Libraries.Select(l => (JsonNode)new JsonObject
                {
                    ["id"] = l.ToString(), ["name"] = Files[l].Name,
                }).ToArray());
            case "create-file":
            {
                var project = Guid.Parse(body["projectId"]!.GetValue<string>());
                var file = AddFile(project, body["name"]!.GetValue<string>());
                AddPage(file, "Page 1");
                return Render(file);
            }
            case "link-file-to-library":
                File(body["fileId"]!).Libraries.Add(Guid.Parse(body["libraryId"]!.GetValue<string>()));
                return new JsonArray();
            case "get-font-variants":
                return new JsonArray(Fonts.Select(f => f.DeepClone()).ToArray());
            case "update-file":
                return Update(body);
            case "create-file-media-object-from-url":
            {
                var url = body["url"]!.GetValue<string>();
                FetchedUrls.Add(url);
                if (!Fetchable.TryGetValue(url, out var image)) throw new FakeError(400, "unable-to-download-from-url", "cannot fetch " + url);
                return Media(image.Width, image.Height, image.MediaType);
            }
            case "upload-file-media-object":
            {
                var type = Uploads[^1].MediaType;
                return Media(320, 200, type);
            }
            case "get-page":
                return new JsonObject { ["objects"] = new JsonObject() };
            default:
                throw new FakeError(404, "not-found", $"The fake knows no command {command}.");
        }
    }

    private static JsonObject Media(int width, int height, string mediaType) => new()
    {
        ["id"] = Guid.NewGuid().ToString(), ["width"] = width, ["height"] = height, ["mtype"] = mediaType, ["isLocal"] = true,
    };

    private FakeFile File(JsonNode id) =>
        Files.TryGetValue(Guid.Parse(id.GetValue<string>()), out var f) ? f : throw new FakeError(404, "object-not-found", "no such file");

    private static JsonObject Render(FakeFile file)
    {
        var index = new JsonObject();
        foreach (var page in file.Pages)
        {
            var objects = new JsonObject();
            foreach (var (id, obj) in page.Objects) objects[id.ToString()] = obj.DeepClone();
            index[page.Id.ToString()] = new JsonObject { ["id"] = page.Id.ToString(), ["name"] = page.Name, ["objects"] = objects };
        }
        var components = new JsonObject();
        foreach (var (id, c) in file.Components) components[id.ToString()] = c.DeepClone();
        return new JsonObject
        {
            ["id"] = file.Id.ToString(), ["name"] = file.Name, ["revn"] = file.Revn, ["vern"] = 0,
            ["features"] = new JsonArray(), ["projectId"] = file.ProjectId.ToString(), ["isShared"] = file.IsShared,
            ["data"] = new JsonObject
            {
                ["pages"] = new JsonArray(file.Pages.Select(p => (JsonNode)p.Id.ToString()).ToArray()),
                ["pagesIndex"] = index,
                ["components"] = components,
            },
        };
    }

    private JsonNode Update(JsonObject body)
    {
        var file = File(body["id"]!);
        if (body["revn"]!.GetValue<long>() != file.Revn)
            throw new FakeError(409, "revn-conflict", "revn is not the stored one");
        var before = file.Revn;
        foreach (var node in body["changes"]!.AsArray())
        {
            var change = node!.AsObject();
            AllChanges.Add((JsonObject)change.DeepClone());
            var type = change["type"]!.GetValue<string>();
            if (type.StartsWith("del-", StringComparison.Ordinal))
                throw new FakeError(400, "not-allowed", $"{type} is refused by this fake");
            Apply(file, type, change);
        }
        file.Revn++;
        return new JsonObject { ["revn"] = before, ["lagged"] = new JsonArray() };
    }

    private static FakePage PageOf(FakeFile file, JsonNode? id) =>
        file.Pages.FirstOrDefault(p => p.Id == Guid.Parse(id!.GetValue<string>()))
        ?? throw new FakeError(400, "no-page", "no such page");

    private static void Apply(FakeFile file, string type, JsonObject change)
    {
        switch (type)
        {
            case "add-page":
            {
                var page = new FakePage { Id = Guid.Parse(change["id"]!.GetValue<string>()), Name = change["name"]!.GetValue<string>() };
                page.Objects[Shapes.Root] = RootFrame();
                file.Pages.Add(page);
                break;
            }
            case "mod-page":
                PageOf(file, change["id"]).Name = change["name"]!.GetValue<string>();
                break;
            case "mov-page":
            {
                // Penpot 2.19.3, changes.cljc :mov-page then data.cljc insert-at-index: the index is a
                // slot of the list as it stands, before the page is taken out of it.
                var page = PageOf(file, change["id"]);
                var index = change["index"]!.GetValue<int>();
                var before = file.Pages.Take(index).Where(p => p != page).ToList();
                var after = file.Pages.Skip(index).Where(p => p != page).ToList();
                file.Pages.Clear();
                file.Pages.AddRange(before);
                file.Pages.Add(page);
                file.Pages.AddRange(after);
                break;
            }
            case "add-obj":
                ApplyAddObj(PageOf(file, change["pageId"]), change);
                break;
            case "mov-objects":
            {
                var page = PageOf(file, change["pageId"]);
                var parentId = change["parentId"]!.GetValue<string>();
                foreach (var shape in change["shapes"]!.AsArray())
                {
                    var shapeId = shape!.GetValue<string>();
                    var oldParent = page.Objects[Guid.Parse(page.Objects[Guid.Parse(shapeId)]["parentId"]!.GetValue<string>())];
                    if (oldParent["id"]!.GetValue<string>() != parentId)
                        oldParent["shapes"] = new JsonArray(oldParent["shapes"]!.AsArray().Where(s => s!.GetValue<string>() != shapeId).Select(s => (JsonNode)JsonValue.Create(s!.GetValue<string>())!).ToArray());
                    var parent = page.Objects[Guid.Parse(parentId)];
                    parent["shapes"] = InsertAtIndex(parent["shapes"] as JsonArray, change["index"]?.GetValue<int>(), shapeId);
                    page.Objects[Guid.Parse(shapeId)]["parentId"] = parentId;
                }
                break;
            }
            case "mod-obj":
            {
                var page = PageOf(file, change["pageId"]);
                var obj = page.Objects[Guid.Parse(change["id"]!.GetValue<string>())];
                foreach (var op in change["operations"]!.AsArray())
                {
                    if (op!["type"]!.GetValue<string>() != "set") throw new FakeError(400, "bad-op", "only set is known");
                    var attr = op["attr"]!.GetValue<string>();
                    var key = string.Concat(attr.Split('-').Select((w, i) => i == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));
                    if (op["val"] is null) obj.Remove(key); else obj[key] = op["val"]!.DeepClone();
                }
                break;
            }
            case "add-component":
            {
                var id = Guid.Parse(change["id"]!.GetValue<string>());
                file.Components[id] = new JsonObject
                {
                    ["id"] = id.ToString(), ["name"] = change["name"]!.DeepClone(), ["path"] = change["path"]!.DeepClone(),
                    ["mainInstanceId"] = change["mainInstanceId"]!.DeepClone(),
                    ["mainInstancePage"] = change["mainInstancePage"]!.DeepClone(),
                };
                if (change["variantId"] is { } variantId) file.Components[id]["variantId"] = variantId.DeepClone();
                if (change["variantProperties"] is { } variantProperties) file.Components[id]["variantProperties"] = variantProperties.DeepClone();
                break;
            }
            case "mod-component":
            {
                // Penpot 2.19.3, components_list.cljc mod-component: annotation, variant-id and
                // variant-properties are dropped when the change does not carry them.
                var component = file.Components[Guid.Parse(change["id"]!.GetValue<string>())];
                foreach (var key in new[] { "annotation", "variantId", "variantProperties" })
                    if (change[key] is { } value) component[key] = value.DeepClone();
                    else component.Remove(key);
                break;
            }
            default:
                throw new FakeError(400, "unknown-change", $"The fake does not know {type}.");
        }
    }
}
