using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed record ShapeSpec(
    string Kind, string Name, double X, double Y, double Width, double Height,
    string? Inside = null, string? Fill = null, string? Text = null, int? FontSize = null, string? Component = null);

public sealed class Draw(PenpotApi api, ClientProfile profile)
{
    public const string DefaultBoardFill = "#FFFFFF";
    public const string DefaultRectangleFill = "#B1B2B5";
    public const int DefaultFontSize = 14;

    private static readonly Regex Color = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);
    private readonly Workspace _ws = new(api);

    public async Task<string> RunAsync(string application, string page, IReadOnlyList<ShapeSpec> shapes, CancellationToken ct)
    {
        if (shapes.Count == 0) throw new ArgumentException("shapes is empty: give at least one shape to draw.");
        foreach (var s in shapes) Validate(s);

        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        var slot = Workspace.FindPage(app.File.Name, layout, page);
        if (slot.Section == Section.References && profile != ClientProfile.Manager)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} is a reference page: open an exploration for the task and draw there.");
        if (slot.Section != Section.WorkInProgress && slot.Section != Section.References)
            throw new InvalidOperationException(
                $"{Workspace.Q(slot.Page.Name)} is in {Workspace.SectionWords(slot.Section)}: draw on an exploration page in work in progress.");

        var pageId = slot.Page.Id;
        var objects = file.Objects(pageId);
        var boards = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var ambiguous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, shape) in objects)
        {
            if (id == Shapes.Root || Workspace.Str(shape["type"]) != "frame") continue;
            var n = Workspace.Str(shape["name"]) ?? "";
            if (!boards.TryAdd(n, id)) ambiguous.Add(n);
        }

        Library? library = null;
        var changes = new List<JsonObject>();
        var lines = new List<string>();
        foreach (var s in shapes)
        {
            var parent = Shapes.Root;
            if (s.Inside is not null)
            {
                if (!boards.TryGetValue(s.Inside, out parent))
                    throw new InvalidOperationException(
                        $"No board named {Workspace.Q(s.Inside)} on {Workspace.Q(slot.Page.Name)}. " +
                        $"Boards: {Workspace.Names(boards.Keys)}. Draw the board first, in this call or an earlier one.");
                if (ambiguous.Contains(s.Inside))
                    throw new InvalidOperationException(
                        $"Several boards of {Workspace.Q(slot.Page.Name)} are named {Workspace.Q(s.Inside)}: ask the person which one is meant, or draw in a board with a unique name.");
            }
            var id = Guid.NewGuid();
            var rect = new Rect(s.X, s.Y, s.Width, s.Height);
            double w = s.Width, h = s.Height;
            switch (s.Kind)
            {
                case "board":
                    changes.Add(Shapes.Board(id, pageId, parent, s.Name, rect, s.Fill ?? DefaultBoardFill));
                    if (!boards.TryAdd(s.Name, id)) { boards[s.Name] = id; }
                    break;
                case "rectangle":
                    changes.Add(Shapes.Rectangle(id, pageId, parent, s.Name, rect, s.Fill ?? DefaultRectangleFill));
                    break;
                case "text":
                    changes.Add(Shapes.Text(id, pageId, parent, s.Name, rect, s.Text!, s.FontSize ?? DefaultFontSize));
                    break;
                default:
                    library ??= await LoadLibraryAsync(file.Id, ct);
                    var component = library.Find(s.Component!);
                    var added = ComponentInstance.Instantiate(pageId, parent, parent, s.X, s.Y,
                        component.LibraryId, component.Id, component.Objects, component.MainInstanceId);
                    added[0]["obj"]!["name"] = s.Name;
                    changes.AddRange(added);
                    var main = component.Objects[component.MainInstanceId];
                    w = main["width"]!.GetValue<double>();
                    h = main["height"]!.GetValue<double>();
                    break;
            }
            lines.Add($"{s.Kind} {Workspace.Q(s.Name)} at {Num(s.X)},{Num(s.Y)}, {Num(w)}×{Num(h)}");
        }

        await api.UpdateFileAsync(file, changes, ct);
        return $"drew {shapes.Count} shapes on {Workspace.Q(slot.Page.Name)}\n" + string.Join("\n", lines);
    }

    private static string Num(double d) => d.ToString("0.##", CultureInfo.InvariantCulture);

    private static void Validate(ShapeSpec s)
    {
        if (s.Kind is not ("board" or "rectangle" or "text" or "component"))
            throw new ArgumentException($"kind « {s.Kind} » is unknown: use board, rectangle, text or component.");
        if (string.IsNullOrWhiteSpace(s.Name)) throw new ArgumentException("A shape has no name: give each shape a name.");
        if (s.Width <= 0 || s.Height <= 0)
            throw new ArgumentException($"{Workspace.Q(s.Name)} has no size: width and height must be above 0.");
        if (s.Fill is not null && !Color.IsMatch(s.Fill))
            throw new ArgumentException($"fill « {s.Fill} » of {Workspace.Q(s.Name)} is not a color: write it as #RRGGBB.");
        if (s.Kind == "text")
        {
            if (string.IsNullOrEmpty(s.Text)) throw new ArgumentException($"{Workspace.Q(s.Name)} is a text without text: give its text.");
            if (s.Fill is not null) throw new ArgumentException($"{Workspace.Q(s.Name)} is a text: its color cannot be set yet, omit fill.");
            if (s.FontSize is <= 0) throw new ArgumentException($"font_size of {Workspace.Q(s.Name)} must be above 0.");
        }
        if (s.Kind == "component" && string.IsNullOrWhiteSpace(s.Component))
            throw new ArgumentException($"{Workspace.Q(s.Name)} is a component without component: give the component's name in the design system.");
    }

    private sealed record FoundComponent(
        Guid LibraryId, Guid Id, Guid MainInstanceId, IReadOnlyDictionary<Guid, JsonObject> Objects);

    private sealed class Library(List<(Guid LibraryId, string LibraryName, PenpotFile File, JsonObject Components)> libs)
    {
        public FoundComponent Find(string name)
        {
            foreach (var (libraryId, _, file, components) in libs)
                foreach (var (key, value) in components)
                {
                    if (value is not JsonObject c || c["deleted"] is JsonValue d && d.TryGetValue<bool>(out var gone) && gone) continue;
                    if (!string.Equals(Workspace.Str(c["name"]), name, StringComparison.OrdinalIgnoreCase)) continue;
                    var pageId = Guid.Parse(Workspace.Str(c["mainInstancePage"])!);
                    return new FoundComponent(libraryId, Guid.Parse(Workspace.Str(c["id"]) ?? key),
                        Guid.Parse(Workspace.Str(c["mainInstanceId"])!), file.Objects(pageId));
                }
            var known = libs.SelectMany(l => l.Components).Select(kv => Workspace.Str(kv.Value?["name"]) ?? "");
            throw new InvalidOperationException(
                $"The design system has no component named {Workspace.Q(name)}. Components: {Workspace.Names(known)}.");
        }
    }

    private async Task<Library> LoadLibraryAsync(Guid fileId, CancellationToken ct)
    {
        var linked = await api.CallAsync("get-file-libraries", new JsonObject { ["fileId"] = fileId.ToString() }, ct) as JsonArray
                     ?? new JsonArray();
        if (linked.Count == 0)
            throw new InvalidOperationException("This file has no design system linked as a library: ask the person to link it, then call again.");
        var libs = new List<(Guid, string, PenpotFile, JsonObject)>();
        foreach (var entry in linked)
        {
            var id = Guid.Parse(Workspace.Str(entry!["id"])!);
            var raw = await api.CallAsync("get-file", new JsonObject { ["id"] = id.ToString() }, ct);
            var components = raw?["data"]?["components"] as JsonObject ?? new JsonObject();
            libs.Add((id, Workspace.Str(entry["name"]) ?? "", PenpotFile.From(raw), components));
        }
        return new Library(libs);
    }
}
