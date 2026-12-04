using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

/// <summary>One variant of a set: the child board and its properties in the order given.</summary>
public sealed record VariantSpec(string Board, IReadOnlyList<KeyValuePair<string, string>> Properties);

public sealed class MakeComponent(PenpotApi api)
{
    private const int MaxPropertyLength = 60;
    private readonly Workspace _ws = new(api);

    public Task<string> RunAsync(string application, string page, string board, CancellationToken ct) =>
        RunAsync(application, page, board, null, ct);

    public Task<string> RunAsync(string application, string page, string board, IReadOnlyList<VariantSpec>? variants, CancellationToken ct) =>
        RunAsync(application, page, board, variants, null, ct);

    /// <param name="note">The component's note (Penpot's annotation): the name of its control in the code, or « écart » with its reason.
    /// On a board that is already a component or a variant set, only the note is set.</param>
    public async Task<string> RunAsync(string application, string page, string board, IReadOnlyList<VariantSpec>? variants, string? note, CancellationToken ct)
    {
        var set = variants is null ? null : CheckProperties(variants);
        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        if (!app.File.IsShared)
            throw new InvalidOperationException(
                $"{Workspace.Q(app.File.Name)} is not shared as a library: components live in the design system. Ask the person which file is the design system.");

        var slot = Workspace.FindPage(app.File.Name, layout, page, Section.References);
        var pageId = slot.Page.Id;
        var objects = file.Objects(pageId);

        var found = objects
            .Where(kv => kv.Key != Shapes.Root && Workspace.Str(kv.Value["type"]) == "frame"
                         && string.Equals(Workspace.Str(kv.Value["name"]), board, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (found.Count == 0)
        {
            var names = objects.Where(kv => kv.Key != Shapes.Root && Workspace.Str(kv.Value["type"]) == "frame")
                .Select(kv => Workspace.Str(kv.Value["name"]) ?? "");
            throw new InvalidOperationException(
                $"No board named {Workspace.Q(board)} on {Workspace.Q(slot.Page.Name)}. Boards: {Workspace.Names(names)}. Give one of them.");
        }
        // The variants of a set carry the set's name: the set is the board meant.
        if (found.Count > 1 && found.Where(kv => kv.Value["isVariantContainer"] is JsonValue vc && vc.TryGetValue<bool>(out var c) && c).ToList() is [var container])
            found = [container];
        if (found.Count > 1)
            throw new InvalidOperationException(
                $"Several boards of {Workspace.Q(slot.Page.Name)} are named {Workspace.Q(board)}: ask the person which one is meant.");
        var (boardId, shape) = found[0];
        var boardName = Workspace.Str(shape["name"]) ?? "";

        if (note is not null && variants is null && NoteOnly(file, boardId, shape) is { Count: > 0 } annotated)
        {
            await api.UpdateFileAsync(file, annotated.Select(c => ComponentChanges.Annotate(c, note)).ToList(), ct);
            return $"note of {Workspace.Q(boardName)} set: {Workspace.Q(note)}" + (annotated.Count > 1 ? $" ({annotated.Count} variants)" : "");
        }

        if (set is not null && NoteOnly(file, boardId, shape) is { Count: > 0 } existing)
            return await AddVariantsAsync(file, pageId, slot.Page.Name, objects, boardId, boardName, existing, set, note, ct);

        var (name, path) = ComponentChanges.Split(boardName);
        if (name.Length == 0)
            throw new InvalidOperationException($"{Workspace.Q(boardName)} has no name to give a component: rename the board, then call again.");
        var full = ComponentChanges.FullName(path, name);
        var taken = file.Components.Select(kv => kv.Value).OfType<JsonObject>()
            .Where(c => !ComponentChanges.IsDeleted(c)
                        && string.Equals(ComponentChanges.FullName(Workspace.Str(c["path"]), Workspace.Str(c["name"])), full, StringComparison.OrdinalIgnoreCase)).ToList();
        if (taken.Count > 0)
        {
            var current = taken.Where(c => c["variantId"] is not null).Select(ComponentChanges.DescribeVariant).ToList();
            throw new InvalidOperationException(
                $"The component {Workspace.Q(full)} exists in {Workspace.Q(app.File.Name)}; no second component was made. Change its variants in place with draw_shapes inside: \"{full} [Prop=Value]\" and change_shapes; " +
                "to add variants to a set, draw each as a child board of the set, then call make_component with board the set and variants the new child boards." + (current.Count > 0 ? $" Its variants: {string.Join("; ", current)}." : ""));
        }

        var seen = new HashSet<Guid>();
        for (Guid? at = boardId; at is { } id && seen.Add(id) && objects.TryGetValue(id, out var s); at = ParentOf(s))
            if (s["componentId"] is not null)
                throw new InvalidOperationException(
                    $"{Workspace.Q(boardName)} is already a component, or sits inside one: make a component from another board, one that is not part of a component.");

        if (shape["isVariantContainer"] is JsonValue self && self.TryGetValue<bool>(out var isSet) && isSet)
            throw new InvalidOperationException(
                $"{Workspace.Q(boardName)} is already a variant set: make a component from another board.");
        if (Guid.TryParse(Workspace.Str(shape["parentId"]), out var parentId) && objects.TryGetValue(parentId, out var parentShape)
            && parentShape["isVariantContainer"] is JsonValue inSet && inSet.TryGetValue<bool>(out var inside) && inside)
            throw new InvalidOperationException(
                $"{Workspace.Q(boardName)} sits inside a variant set: a variant is a component already, make a component from another board.");

        var changes = new List<JsonObject>();
        var visited = new HashSet<Guid> { boardId };
        void Walk(JsonObject parent)
        {
            if (parent["shapes"] is not JsonArray kids) return;
            foreach (var kid in kids)
            {
                if (!Guid.TryParse(Workspace.Str(kid), out var kidId) || !objects.TryGetValue(kidId, out var child) || !visited.Add(kidId)) continue;
                changes.Add(ComponentChanges.MarkMainChild(kidId, pageId, child));
                Walk(child);
            }
        }

        if (set is not null)
        {
            var children = ChildBoards(objects, shape, boardName, slot.Page.Name);
            var byName = children.ToDictionary(c => c.Name, c => c.Id, StringComparer.OrdinalIgnoreCase);
            var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var v in set)
            {
                if (!byName.ContainsKey(v.Board))
                    throw new InvalidOperationException(
                        $"{Workspace.Q(v.Board)} is not a board directly inside {Workspace.Q(boardName)}. Child boards: {Workspace.Names(children.Select(c => c.Name))}. Give one of them.");
                if (!listed.Add(v.Board))
                    throw new InvalidOperationException($"{Workspace.Q(v.Board)} is listed twice in variants: list each child board once.");
            }
            var missing = children.Where(c => !listed.Contains(c.Name)).Select(c => c.Name).ToList();
            if (missing.Count > 0)
                throw new InvalidOperationException(
                    $"variants must list every child board of {Workspace.Q(boardName)}; missing: {Workspace.Names(missing)}.");

            if (full != boardName) changes.Add(ComponentChanges.Rename(boardId, pageId, full));
            changes.Add(ComponentChanges.MarkVariantContainer(boardId, pageId));
            var lines = new List<string>();
            foreach (var v in set)
            {
                var childId = byName[v.Board];
                var component = Guid.NewGuid();
                changes.Add(ComponentChanges.AddVariantComponent(component, name, path, childId, pageId, boardId, v.Properties));
                changes.Add(ComponentChanges.MarkVariantRoot(childId, pageId, component, file.Id, full, boardId, v.Properties));
                visited.Add(childId);
                Walk(objects[childId]);
                lines.Add(Workspace.Q(string.Join(", ", v.Properties.Select(p => $"{p.Key}={p.Value}"))));
            }
            AddNotes(changes, note);
            await api.UpdateFileAsync(file, changes, ct);
            return $"variant set {Workspace.Q(full)} on {Workspace.Q(slot.Page.Name)}: {set.Count} variants\n" + string.Join("\n", lines)
                + (note is null ? "" : $"\nnote: {Workspace.Q(note)}");
        }

        if (full != boardName) changes.Add(ComponentChanges.Rename(boardId, pageId, full));
        var componentId = Guid.NewGuid();
        changes.Add(ComponentChanges.AddComponent(componentId, name, path, boardId, pageId));
        changes.Add(ComponentChanges.MarkMainRoot(boardId, pageId, componentId, file.Id));
        Walk(shape);
        AddNotes(changes, note);

        await api.UpdateFileAsync(file, changes, ct);
        return $"component {Workspace.Q(full)} made from board {Workspace.Q(boardName)} on {Workspace.Q(slot.Page.Name)}"
            + (note is null ? "" : $", note {Workspace.Q(note)}");

        Guid? ParentOf(JsonObject o) =>
            Guid.TryParse(Workspace.Str(o["parentId"]), out var p) && p != Shapes.Root ? p : null;
    }

    private async Task<string> AddVariantsAsync(PenpotFile file, Guid pageId, string pageName, IReadOnlyDictionary<Guid, JsonObject> objects,
        Guid boardId, string boardName, List<JsonObject> existing, IReadOnlyList<VariantSpec> given, string? note, CancellationToken ct)
    {
        var order = ComponentChanges.VariantProperties(existing[0]).Keys.ToList();
        var (name, path) = ComponentChanges.Split(boardName);
        var full = ComponentChanges.FullName(path, name);
        var changes = new List<JsonObject>();
        var lines = new List<string>();
        var combinations = existing.Select(c => ComponentChanges.VariantProperties(c)).ToList();
        foreach (var v in given)
        {
            var child = objects.Where(kv => Workspace.Str(kv.Value["parentId"]) == boardId.ToString() && Workspace.Str(kv.Value["type"]) == "frame"
                                           && string.Equals(Workspace.Str(kv.Value["name"]), v.Board, StringComparison.OrdinalIgnoreCase)).ToList();
            if (child.Count == 0)
                throw new InvalidOperationException($"{Workspace.Q(v.Board)} is not a board directly inside {Workspace.Q(boardName)}: draw it inside the set first (a board that is a variant already carries the name of the set).");
            var fresh = child.Where(kv => kv.Value["componentId"] is null).ToList();
            if (fresh.Count == 0)
                throw new InvalidOperationException($"{Workspace.Q(v.Board)} is already a variant of {Workspace.Q(boardName)}: list only boards that are not variants yet.");
            if (fresh.Count > 1)
                throw new InvalidOperationException($"Several child boards of {Workspace.Q(boardName)} are named {Workspace.Q(v.Board)}: rename them apart.");
            var (childId, childShape) = fresh[0];
            var map = v.Properties.ToDictionary(p => p.Key, p => p.Value);
            if (map.Count != order.Count || order.Any(n => !map.ContainsKey(n)))
                throw new InvalidOperationException(
                    $"Variant {Workspace.Q(v.Board)} has other property names than the set {Workspace.Q(boardName)} ({Workspace.Names(order)}): every variant needs the same properties.");
            var properties = order.Select(n => new KeyValuePair<string, string>(n, map[n])).ToList();
            if (combinations.Any(c => order.All(n => string.Equals(c.GetValueOrDefault(n), map[n], StringComparison.OrdinalIgnoreCase))))
                throw new InvalidOperationException(
                    $"Variant {Workspace.Q(v.Board)} has the same property values as a variant of {Workspace.Q(boardName)} already: each variant needs its own combination.");
            combinations.Add(map);
            var component = Guid.NewGuid();
            changes.Add(ComponentChanges.AddVariantComponent(component, name, path, childId, pageId, boardId, properties));
            changes.Add(ComponentChanges.MarkVariantRoot(childId, pageId, component, file.Id, full, boardId, properties));
            var visited = new HashSet<Guid> { childId };
            void Walk(JsonObject parent)
            {
                foreach (var kid in parent["shapes"] as JsonArray ?? [])
                    if (Guid.TryParse(Workspace.Str(kid), out var kidId) && objects.TryGetValue(kidId, out var inner) && visited.Add(kidId))
                    {
                        changes.Add(ComponentChanges.MarkMainChild(kidId, pageId, inner));
                        Walk(inner);
                    }
            }
            Walk(childShape);
            lines.Add(Workspace.Q(string.Join(", ", properties.Select(p => $"{p.Key}={p.Value}"))));
        }
        AddNotes(changes, note);
        await api.UpdateFileAsync(file, changes, ct);
        return $"{given.Count} variants added to the set {Workspace.Q(full)} on {Workspace.Q(pageName)}, its {existing.Count} variants untouched\n" + string.Join("\n", lines)
            + (note is null ? "" : $"\nnote: {Workspace.Q(note)}");
    }

    /// <summary>add-component takes no annotation: Penpot's editor sets it with mod-component, and so does this.</summary>
    private static void AddNotes(List<JsonObject> changes, string? note)
    {
        if (note is null) return;
        foreach (var added in changes.Where(c => Workspace.Str(c["type"]) == "add-component").ToList())
            changes.Add(ComponentChanges.Annotate(added, note));
    }

    /// <summary>The components whose main is this board, or the variants of this variant set; empty when it is neither.</summary>
    private static List<JsonObject> NoteOnly(PenpotFile file, Guid boardId, JsonObject shape)
    {
        var isSet = shape["isVariantContainer"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        return file.Components.Select(kv => kv.Value).OfType<JsonObject>()
            .Where(c => !ComponentChanges.IsDeleted(c))
            .Where(c => isSet
                ? Workspace.Str(c["variantId"]) == boardId.ToString()
                : Workspace.Str(c["mainInstanceId"]) == boardId.ToString())
            .ToList();
    }

    private static List<(Guid Id, string Name)> ChildBoards(
        IReadOnlyDictionary<Guid, JsonObject> objects, JsonObject container, string containerName, string pageName)
    {
        var children = new List<(Guid Id, string Name)>();
        if (container["shapes"] is JsonArray kids)
            foreach (var kid in kids)
            {
                if (!Guid.TryParse(Workspace.Str(kid), out var kidId) || !objects.TryGetValue(kidId, out var child)) continue;
                var childName = Workspace.Str(child["name"]) ?? "";
                if (Workspace.Str(child["type"]) != "frame")
                    throw new InvalidOperationException(
                        $"{Workspace.Q(childName)} in {Workspace.Q(containerName)} is not a board: a variant set holds only boards, move it out or wrap it in a board.");
                if (child["componentId"] is not null)
                    throw new InvalidOperationException(
                        $"{Workspace.Q(childName)} in {Workspace.Q(containerName)} is already a component: a variant set holds boards that are not components.");
                children.Add((kidId, childName));
            }
        if (children.Count == 0)
            throw new InvalidOperationException($"{Workspace.Q(containerName)} holds no board on {Workspace.Q(pageName)}: a variant set needs child boards.");
        var twice = children.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (twice.Count > 0)
            throw new InvalidOperationException(
                $"Several child boards of {Workspace.Q(containerName)} share a name ({Workspace.Names(twice)}): ask the person which is which, or rename them.");
        return children;
    }

    /// <summary>Trims names and values, checks them, and puts every variant's properties in the order of the first variant.</summary>
    private static List<VariantSpec> CheckProperties(IReadOnlyList<VariantSpec> variants)
    {
        if (variants.Count is < 1 or > 20)
            throw new ArgumentException("variants must hold 1 to 20 variants: give them and call again.");
        var result = new List<VariantSpec>();
        List<string>? order = null;
        foreach (var v in variants)
        {
            var label = Workspace.Q(v.Board);
            if (string.IsNullOrWhiteSpace(v.Board)) throw new ArgumentException("A variant has no board: give the name of a child board.");
            if (v.Properties.Count == 0) throw new ArgumentException($"Variant {label} has no properties: give at least one, e.g. {{\"State\": \"Hover\"}}.");
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            var names = new List<string>();
            foreach (var (rawName, rawValue) in v.Properties)
            {
                string n = rawName.Trim(), val = rawValue.Trim();
                foreach (var (what, text) in new[] { ("property name", n), ("property value", val) })
                {
                    if (text.Length == 0) throw new ArgumentException($"Variant {label} has an empty {what}: give a text.");
                    if (text.Length > MaxPropertyLength)
                        throw new ArgumentException($"Variant {label} has a {what} over {MaxPropertyLength} characters: shorten {Workspace.Q(text)}.");
                    if (text.Contains(',') || text.Contains('='))
                        throw new ArgumentException($"Variant {label} has a {what} with ',' or '=': remove it from {Workspace.Q(text)}.");
                }
                if (!map.TryAdd(n, val))
                    throw new ArgumentException($"Variant {label} gives property {Workspace.Q(n)} twice: give it once.");
                names.Add(n);
            }
            order ??= names;
            if (names.Count != order.Count || names.Except(order).Any())
                throw new ArgumentException(
                    $"Variant {label} has other property names than the first variant ({Workspace.Names(order)}): every variant needs the same properties.");
            result.Add(new VariantSpec(v.Board.Trim(), order.Select(n => new KeyValuePair<string, string>(n, map[n])).ToList()));
        }
        for (var i = 0; i < result.Count; i++)
            for (var j = i + 1; j < result.Count; j++)
                if (result[i].Properties.Zip(result[j].Properties).All(z => string.Equals(z.First.Value, z.Second.Value, StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException(
                        $"Variants {Workspace.Q(result[i].Board)} and {Workspace.Q(result[j].Board)} have the same property values: each variant needs its own combination.");
        return result;
    }
}
