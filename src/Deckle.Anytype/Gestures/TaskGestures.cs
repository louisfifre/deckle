using System.Diagnostics;
using System.Text.Json.Nodes;
using Deckle.Anytype;

namespace Deckle.Anytype;

public sealed class TaskGestures(AnytypeApiClient api, NameResolver resolver, AnytypeV2Client v2)
{
    readonly AnytypeV2ObjectReader _reader = new(v2);
    readonly AnytypeV2Writer _writer = new(v2);

    const int MaxBlockRun = 256;

    public async Task<string> CreateAsync(
        string project, string name, string type,
        int? priority = null, IReadOnlyList<string>? checklist = null, string? notes = null,
        string? dueDate = null, double? timeEstimated = null, string? doneDefinition = null,
        string? slot = null, string? orchestratedBy = null,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        string typeKey = DevSpace.TaskType.Resolve(type)
            ?? throw new ArgumentException(
                $"Type de tâche inconnu « {type} ».", nameof(type));

        string? day = null;
        if (!string.IsNullOrWhiteSpace(dueDate))
        {
            if (!DateOnly.TryParseExact(dueDate.Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out DateOnly parsed))
                throw new ArgumentException(
                    $"Date cible « {dueDate} » illisible : attendu AAAA-MM-JJ, par exemple 2026-11-10.", nameof(dueDate));
            day = parsed.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }
        if (timeEstimated is double hours && (hours <= 0 || double.IsNaN(hours) || double.IsInfinity(hours)))
            throw new ArgumentException(
                $"Temps estimé « {timeEstimated} » refusé : un nombre d'heures plus grand que zéro.", nameof(timeEstimated));
        string definition = (doneDefinition ?? "").Trim();

        var items = (checklist ?? []).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        string text = MarkdownBody.PrepareForWrite((notes ?? "").Trim());

        if (items.Count > MaxBlockRun)
            throw new ArgumentException(
                $"Trop de sous-tâches à la création : {items.Count} (maximum {MaxBlockRun}). "
                + "Crée la tâche avec les premières, puis ajoute le reste avec task_subtask.",
                nameof(checklist));

        string projectId = await resolver.ResolveAsync(
            project, new[] { DevSpace.Types.Project }, NameMatch.Exact, ct);

        string? orchestratorId = string.IsNullOrWhiteSpace(orchestratedBy)
            ? null
            : await resolver.ResolveAsync(orchestratedBy, new[] { DevSpace.Types.Task }, NameMatch.Exact, ct);

        (string? slotKey, string? slotName, string? slotNote) = await ResolveSlotAsync(slot, ct);

        var props = new JsonObject
        {
            [DevSpace.Props.Projects] = new JsonArray(projectId),
            [DevSpace.Props.TaskType] = new JsonArray(DisplayType(typeKey)),
        };

        if (orchestratorId is not null)
            props[DevSpace.Props.OrchestratedBy] = new JsonArray(orchestratorId);

        if (priority is int level)
        {
            DevSpace.Priority.KeyFor(level);
            props[DevSpace.Props.Priority] = new JsonArray(
                level.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (day is not null) props[DevSpace.Props.DueDate] = day;
        if (definition.Length > 0) props[DevSpace.Props.DoneDefinition] = definition;
        if (timeEstimated is double estimate) props[DevSpace.Props.TimeEstimated] = estimate;
        if (slotKey is not null && slotName is not null) props[slotKey] = new JsonArray(slotName);

        var payload = new JsonObject
        {
            ["type"] = DevSpace.Types.Task,
            ["name"] = name,
            ["properties"] = props,
        };

        AnytypeV2WriteReceipt receipt = await _writer.CreateObjectAsync(payload, ct: ct);
        string id = receipt.Body?["id"] is JsonValue idValue && idValue.TryGetValue(out string? created)
            ? created ?? ""
            : "";

        if (items.Count > 0 || text.Length > 0)
            await FillSectionsAsync(id, items, text, ct);

        sw.Stop();
        DeckleAnytypeSource.Log.GestureCompleted("task_create", sw.Elapsed.TotalMilliseconds);

        var facts = new List<string> { $"Tâche créée : {name}", $"id : {id}", $"Type : {DisplayType(typeKey)}" };
        if (priority is int p) facts.Add($"Priorité : {p}");
        facts.Add(day is null ? "Date cible : aucune (pas encore placée)" : $"Date cible : {day}");
        if (timeEstimated is double h) facts.Add($"Temps estimé : {Hours(h)} h");
        if (orchestratorId is not null) facts.Add($"Orchestré par : {orchestratorId}");
        if (slotName is not null) facts.Add($"Créneau : {slotName}");
        if (slotNote is not null) facts.Add(slotNote);
        if (items.Count > 0) facts.Add($"Sous-tâches : {items.Count}");
        return string.Join('\n', facts);
    }

    static string Hours(double h) => h.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));

    async Task<(string? Key, string? Name, string? Note)> ResolveSlotAsync(string? slot, CancellationToken ct)
    {
        LiveSelect? live = await LiveSelect.FindAsync(api, DevSpace.Slot.Keys, DevSpace.Slot.Name, ct);
        if (live is null)
            return (null, null, $"Créneau : non posé, l'espace n'a pas encore de propriété « {DevSpace.Slot.Name} ».");

        string wanted = string.IsNullOrWhiteSpace(slot) ? DevSpace.Slot.Default : slot;
        if (live.OptionName(wanted, DevSpace.Props.Slot) is { } option) return (live.Key, option, null);
        if (!string.IsNullOrWhiteSpace(slot)) throw live.Unknown(slot, nameof(slot));
        string defaultName = PmTerms.Display.OptionName(DevSpace.Props.Slot, DevSpace.Slot.Default);
        return (null, null, $"Créneau : non posé, « {live.Name} » n'a pas d'option « {defaultName} ».");
    }

    async Task FillSectionsAsync(
        string id, IReadOnlyList<string> items, string notes, CancellationToken ct)
    {
        try
        {
            if (id.Length == 0)
                throw new InvalidOperationException("l'identifiant de la tâche n'a pas été renvoyé");

            AnytypeV2ObjectDocument doc = await _reader.ReadAsync(id, ct: ct);
            IReadOnlyList<AnytypeV2Op> ops = PlanFill(doc.Blocks, items, notes);

            AnytypeV2WriteOptions? options = doc.ETag is not null
                ? new AnytypeV2WriteOptions { IfMatch = doc.ETag }
                : null;
            await _writer.ApplyObjectOpsAsync(id, ops, options, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            string cause = ex is AnytypeV2Exception { IsStaleEtag: true }
                ? "elle a changé entre sa lecture et l'écriture"
                : ex.Message;
            throw new InvalidOperationException(
                $"Tâche créée (id : {id}) mais ses sections n'ont pas été remplies ({cause}). "
                + "Ne la recrée pas : complète-la avec task_subtask et replace_section.",
                ex);
        }
    }

    static List<AnytypeV2Op> PlanFill(JsonArray? blocks, IReadOnlyList<string> items, string notes)
    {
        var ops = new List<AnytypeV2Op>();

        if (items.Count > 0)
        {
            ChecklistLayout layout = ScanChecklist(blocks);
            int next = 0;
            AnytypeV2Placement where = layout.AfterChecklist;
            if (layout.EmptySlot is { } slot)
            {
                ops.Add(AnytypeV2BlockOps.UpdateBlock(
                    AnytypeV2BlockRef.ById(slot),
                    new JsonObject { ["text"] = items[0], ["checked"] = false }));
                next = 1;
                where = AnytypeV2Placement.After(slot);
            }

            if (next < items.Count)
                ops.Add(AnytypeV2BlockOps.InsertBlocks(
                    where,
                    items.Skip(next).Select(item => AnytypeV2Block.Create("checkbox", item, false))));
        }

        if (notes.Length > 0)
        {
            BlockSections.Located section = null!;
            string heading = "";
            foreach (string candidate in ReadGestures.NotesHeadings)
            {
                section = BlockSections.Locate(blocks, candidate);
                heading = candidate;
                if (section.Outcome != BlockSections.Outcome.NotFound) break;
            }

            ops.Add(section.Outcome switch
            {
                BlockSections.Outcome.Found => AnytypeV2BlockOps.InsertMarkdown(
                    AnytypeV2Placement.After(section.HeadingId), notes),
                BlockSections.Outcome.NotFound => AnytypeV2BlockOps.InsertMarkdown(
                    AnytypeV2Placement.End, $"## {ReadGestures.NotesHeading}\n{notes}"),
                _ => throw new InvalidOperationException(
                    $"{section.MatchCount} titres « {heading} » : la section des notes est ambiguë"),
            });
        }

        return ops;
    }

    public async Task<string> SubtaskAsync(
        string task, string label, bool done, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        label = RequireChecklistLabel(label);

        string taskId = await resolver.ResolveAsync(
            task, new[] { DevSpace.Types.Task }, NameMatch.Exact, ct);

        using var _ = await api.AcquireWriteScopeAsync("task_subtask", taskId, ct);

        AnytypeV2ObjectDocument doc = await _reader.ReadAsync(taskId, ct: ct);
        string objName = NameOf(doc, task);

        ChecklistPlan plan = PlanChecklist(doc.Blocks, label, done);

        AnytypeV2WriteOptions? options = plan.DependsOnRead && doc.ETag is not null
            ? new AnytypeV2WriteOptions { IfMatch = doc.ETag }
            : null;
        try
        {
            await _writer.ApplyObjectOpsAsync(taskId, [plan.Op], options, ct);
        }
        catch (AnytypeV2Exception ex) when (ex.IsStaleEtag)
        {
            throw new InvalidOperationException(
                $"{objName} a changé depuis la lecture : la sous-tâche « {label} » n'a pas été ajoutée " +
                "(rien n'a été écrit). Relance task_subtask pour repartir de la version actuelle.");
        }

        sw.Stop();
        DeckleAnytypeSource.Log.GestureCompleted("task_subtask", sw.Elapsed.TotalMilliseconds);

        return plan.Outcome switch
        {
            ChecklistOutcome.Added    => $"Sous-tâche ajoutée à {objName} : {label}",
            ChecklistOutcome.Checked  => $"Sous-tâche cochée dans {objName} : {label}",
            _                         => $"Sous-tâche décochée dans {objName} : {label}",
        };
    }

    enum ChecklistOutcome { Added, Checked, Unchecked }

    readonly record struct ChecklistPlan(AnytypeV2Op Op, bool DependsOnRead, ChecklistOutcome Outcome);

    static ChecklistPlan PlanChecklist(JsonArray? blocks, string label, bool done)
    {
        ChecklistLayout layout = ScanChecklist(blocks);

        List<string> matches = layout.Items
            .Where(item => MarkdownBody.Unescape(item.Text).Contains(
                MarkdownBody.Unescape(label), StringComparison.OrdinalIgnoreCase))
            .Select(item => item.Id)
            .ToList();

        if (matches.Count > 1)
            throw new InvalidOperationException(
                $"Sous-tâche « {label} » ambiguë : {matches.Count} lignes correspondent. "
                + "Utilise un libellé plus précis.");

        if (matches.Count == 1)
            return new(
                AnytypeV2BlockOps.SetChecked(AnytypeV2BlockRef.ById(matches[0]), done),
                DependsOnRead: false,
                done ? ChecklistOutcome.Checked : ChecklistOutcome.Unchecked);

        if (layout.EmptySlot is not null)
            return new(
                AnytypeV2BlockOps.UpdateBlock(
                    AnytypeV2BlockRef.ById(layout.EmptySlot),
                    new JsonObject { ["text"] = label, ["checked"] = done }),
                DependsOnRead: true,
                ChecklistOutcome.Added);

        return new(
            AnytypeV2BlockOps.InsertBlocks(
                layout.AfterChecklist, [AnytypeV2Block.Create("checkbox", label, done)]),
            DependsOnRead: true,
            ChecklistOutcome.Added);
    }

    sealed record ChecklistLayout(
        IReadOnlyList<(string Id, string Text)> Items, string? EmptySlot, string? Heading)
    {
        public AnytypeV2Placement AfterChecklist =>
            Items.Count > 0 ? AnytypeV2Placement.After(Items[^1].Id)
            : Heading is not null ? AnytypeV2Placement.After(Heading)
            : AnytypeV2Placement.End;
    }

    static ChecklistLayout ScanChecklist(JsonArray? blocks)
    {
        var items = new List<(string Id, string Text)>();
        string? emptySlot = null, heading = null;
        foreach (JsonNode? node in blocks ?? [])
        {
            if (node is not JsonObject block || TextOf(block, "id") is not { Length: > 0 } id)
                continue;

            string type = TextOf(block, "type") ?? "";
            string text = (TextOf(block, "text") ?? "").Trim();

            if (heading is null && IsChecklistHeading(type, text)) heading = id;
            if (type != "checkbox") continue;

            if (text.Length == 0) emptySlot ??= id;
            else items.Add((id, text));
        }
        return new(items, emptySlot, heading);
    }

    static bool IsChecklistHeading(string blockType, string text)
        => (blockType.StartsWith("heading_", StringComparison.Ordinal) || blockType == "header_4")
            && MarkdownBody.Unescape(text)
                .Equals(ReadGestures.ChecklistHeading, StringComparison.OrdinalIgnoreCase);

    static string? TextOf(JsonObject block, string name)
        => block[name] is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    static string RequireChecklistLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("Le libellé de sous-tâche ne peut pas être vide.", nameof(label));
        return label.Trim();
    }

    static string NameOf(AnytypeV2ObjectDocument doc, string fallback)
        => doc.Properties?["name"] is JsonValue value
            && value.TryGetValue(out string? name)
            && !string.IsNullOrEmpty(name)
                ? name
                : fallback;

    static string DisplayType(string typeKey)
        => DevSpace.TaskType.NameFor(typeKey) ?? typeKey;
}
