using System.Text;
using System.Text.Json.Nodes;
using Deckle.Anytype;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

public sealed class ReadGestures(NameResolver resolver, AnytypeV2Client v2)
{
    readonly AnytypeV2ObjectReader _reader = new(v2);
    readonly AnytypeV2Searcher _searcher = new(v2);

    public const string ChecklistHeading = "Sous-tâches";
    public const string NotesHeading = "Details";
    public static readonly string[] NotesHeadings = ["À savoir", NotesHeading];

    public async Task<string> TaskPropertiesAsync(string task, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        Loaded obj = await LoadAsync(task, DevSpace.Types.Task, withMarkdown: false, ct);

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: obj.Props.Checkbox(DevSpace.Props.Done));
        await AppendPropertiesAsync(sb, obj, DevSpace.Types.Task, ct);

        if (DevSpace.TaskType.Resolve(obj.Props.Select(DevSpace.Props.TaskType) ?? "")
            == DevSpace.TaskType.Orchestration)
            await AppendOrchestratedTasksAsync(sb, obj.Id, ct);

        DeckleAnytypeSource.Log.GestureCompleted("task_properties", Elapsed(started));
        return sb.ToString();
    }

    async Task<IReadOnlyList<AnytypeV2SearchRow>> OrchestratedTasksAsync(string orchestrationId, CancellationToken ct) =>
        await _searcher.SearchAllAsync(
            new AnytypeV2SearchRequest
            {
                Type = DevSpace.Types.Task,
                Filters = [AnytypeV2SearchFilter.In(DevSpace.Props.OrchestratedBy, [orchestrationId])],
                Fields = [DevSpace.Props.Done, DevSpace.Props.Archive, DevSpace.Props.TaskType, DevSpace.Props.Priority],
            }, ct);

    static bool IsOpen(AnytypeV2SearchRow t) =>
        !t.Properties.Checkbox(DevSpace.Props.Done) && !t.Properties.Checkbox(DevSpace.Props.Archive);

    async Task AppendOrchestratedTasksAsync(StringBuilder sb, string orchestrationId, CancellationToken ct)
    {
        IReadOnlyList<AnytypeV2SearchRow> rows = await OrchestratedTasksAsync(orchestrationId, ct);

        if (rows.Count == 0)
        {
            sb.Append("\nTâches orchestrées : aucune.");
            return;
        }

        int open = 0;
        var lines = new StringBuilder();
        foreach (AnytypeV2SearchRow t in rows)
        {
            bool archived = t.Properties.Checkbox(DevSpace.Props.Archive);
            bool done = t.Properties.Checkbox(DevSpace.Props.Done);
            if (!done && !archived) open++;
            lines.Append('\n').Append(done ? "[x] " : "[ ] ").Append(t.Name.Length > 0 ? t.Name : "(sans titre)");
            if (archived) lines.Append(" · archivée");
            lines.Append(" · id : ").Append(t.Id);
        }
        sb.Append("\nTâches orchestrées : ").Append(rows.Count).Append(", ouvertes : ").Append(open).Append(lines);
    }

    public async Task<string> TaskChecklistAsync(string task, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        Loaded obj = await LoadAsync(task, DevSpace.Types.Task, withMarkdown: true, ct);

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: obj.Props.Checkbox(DevSpace.Props.Done));

        AppendChecklist(sb, obj.Markdown);

        DeckleAnytypeSource.Log.GestureCompleted("task_checklist", Elapsed(started));
        return sb.ToString();
    }

    static void AppendChecklist(StringBuilder sb, string markdown)
    {
        IReadOnlyList<MarkdownBody.ChecklistItem> items = MarkdownBody.ChecklistItems(markdown);
        foreach (MarkdownBody.ChecklistItem item in items)
            sb.Append('\n').Append(item.Done ? "- [x] " : "- [ ] ").Append(item.Label);
        sb.Append(items.Count == 0
            ? "\nAucune sous-tâche."
            : $"\nCochées : {items.Count(i => i.Done)} / {items.Count}");
    }

    public async Task<string> TaskReportsAsync(string task, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        Loaded obj = await LoadAsync(task, DevSpace.Types.Task, withMarkdown: false, ct);

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: null);
        await AppendReportsAsync(sb, obj.Id, ct);

        DeckleAnytypeSource.Log.GestureCompleted("task_reports", Elapsed(started));
        return sb.ToString();
    }

    public async Task<string> OrchestrationOverviewAsync(string task, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        Loaded obj = await LoadAsync(task, DevSpace.Types.Task, withMarkdown: false, ct);

        if (DevSpace.TaskType.Resolve(obj.Props.Select(DevSpace.Props.TaskType) ?? "")
            != DevSpace.TaskType.Orchestration)
            throw new InvalidOperationException(
                $"{obj.Name} n'est pas une tâche d'orchestration (type Orchestrer) : "
                + "lis-la avec task_properties.");
        string body = MarkdownBody.DropTitle(await MarkdownOfAsync(obj.Id, ct), obj.Props.Name);

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: obj.Props.Checkbox(DevSpace.Props.Done));
        AppendFact(sb, "Définition de fini", obj.Props.Text(DevSpace.Props.DoneDefinition));
        AppendChecklist(sb, body);
        await AppendReportsAsync(sb, obj.Id, ct);

        IReadOnlyList<AnytypeV2SearchRow> rows = await OrchestratedTasksAsync(obj.Id, ct);
        if (rows.Count == 0)
        {
            sb.Append("\nTâches orchestrées : aucune.");
        }
        else
        {
            sb.Append("\nTâches orchestrées : ").Append(rows.Count);
            foreach (AnytypeV2SearchRow t in rows)
            {
                sb.Append('\n').Append(t.Properties.Checkbox(DevSpace.Props.Done) ? "[x] " : "[ ] ")
                    .Append(t.Name.Length > 0 ? t.Name : "(sans titre)");
                if (t.Properties.Checkbox(DevSpace.Props.Archive)) sb.Append(" · archivée");
                sb.Append(" · id : ").Append(t.Id).Append(" — ");

                IReadOnlyList<AnytypeV2SearchRow> latest = await ReportsOfTaskAsync(t.Id, limit: 1, ct);
                string? last = latest.Count == 0 ? null : ReportLines.LastEntry(await MarkdownOfAsync(latest[0].Id, ct));
                sb.Append(last ?? "aucun rapport");
            }
        }
        sb.Append("\nTâches ouvertes : ").Append(rows.Count(IsOpen));

        DeckleAnytypeSource.Log.GestureCompleted("orchestration_overview", Elapsed(started));
        return sb.ToString();
    }

    async Task<IReadOnlyList<AnytypeV2SearchRow>> ReportsOfTaskAsync(string taskId, int? limit, CancellationToken ct)
    {
        var request = new AnytypeV2SearchRequest
        {
            Type = DevSpace.Types.Report,
            Filters = [AnytypeV2SearchFilter.In(DevSpace.Props.Tasks, [taskId])],
            Sorts = [new AnytypeV2SearchSort(DevSpace.Native.CreatedDate, Descending: true)],
            Fields = [DevSpace.Native.CreatedDate],
        };
        if (limit is int n) return (await _searcher.SearchPageAsync(request, offset: 0, limit: n, ct)).Rows;
        return await _searcher.SearchAllAsync(request, ct);
    }

    async Task<string> MarkdownOfAsync(string id, CancellationToken ct)
    {
        AnytypeV2ObjectDocument md = await _reader.ReadAsync(
            id, new AnytypeV2ObjectReadOptions { Markdown = true }, ct);
        return md.Body["markdown"]?.GetValue<string>() ?? "";
    }

    async Task AppendReportsAsync(StringBuilder sb, string taskId, CancellationToken ct)
    {
        IReadOnlyList<AnytypeV2SearchRow> reports = await ReportsOfTaskAsync(taskId, limit: null, ct);
        if (reports.Count == 0)
        {
            sb.Append("\nRapports : aucun rapport");
            return;
        }

        sb.Append("\nRapports : ").Append(reports.Count);
        foreach (AnytypeV2SearchRow r in reports)
        {
            string markdown = await MarkdownOfAsync(r.Id, ct);
            string date = ReportLines.Day(markdown) ?? r.Properties.Day(DevSpace.Native.CreatedDate) ?? "?";
            string? closing = ReportLines.ClosingEntry(markdown);
            sb.Append('\n').Append(date).Append(" · ").Append(r.Id);
            if (closing is not null) sb.Append(" — ").Append(closing);
        }
    }

    public async Task<string> TaskNotesAsync(string task, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        Loaded obj = await LoadAsync(task, DevSpace.Types.Task, withMarkdown: true, ct);

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: obj.Props.Checkbox(DevSpace.Props.Done));

        string body = obj.Markdown;
        string? source = null;
        foreach (string heading in NotesHeadings)
            if (MarkdownBody.TryReadSection(body, heading, out string content)) { source = content; break; }
        string notes = string.Join('\n', MarkdownBody.WithoutChecklistLines(source ?? body).Split('\n')
            .Where(l => !IsHeading(l, ChecklistHeading)));

        string clean = MarkdownBody.Clean(notes);
        sb.Append('\n').Append(clean.Length > 0 ? clean : "Aucune note.");

        DeckleAnytypeSource.Log.GestureCompleted("task_notes", Elapsed(started));
        return sb.ToString();
    }

    public async Task<string> EpicPropertiesAsync(string epic, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        Loaded obj = await LoadAsync(epic, DevSpace.Types.Epic, withMarkdown: false, ct);

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: null);
        await AppendPropertiesAsync(sb, obj, DevSpace.Types.Epic, ct);

        DeckleAnytypeSource.Log.GestureCompleted("project_properties", Elapsed(started));
        return sb.ToString();
    }

    public async Task<string> ReportJournalAsync(string report, int last = 20, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        if (last < 1) throw new ArgumentException("last doit valoir au moins 1.", nameof(last));
        Loaded obj = await LoadAsync(report, DevSpace.Types.Report, withMarkdown: true, ct);

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: null);
        AppendFact(sb, "Tâches liées", await NamesAsync(obj.Props.ObjectIds(DevSpace.Props.Tasks), ct));

        IReadOnlyList<string> entries = MarkdownBody.JournalEntries(obj.Markdown);
        int skipped = Math.Max(0, entries.Count - last);
        if (skipped > 0) sb.Append($"\n… {skipped} entrée(s) avant");
        foreach (string entry in entries.Skip(skipped)) sb.Append('\n').Append(entry);
        if (entries.Count == 0) sb.Append("\nJournal vide.");

        DeckleAnytypeSource.Log.GestureCompleted("report_journal", Elapsed(started));
        return sb.ToString();
    }

    public async Task<string> IdeaTextAsync(string idea, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        Loaded obj = await LoadAsync(idea, DevSpace.Types.Idea, withMarkdown: true, ct);

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: null);
        string text = MarkdownBody.Clean(obj.Markdown);
        if (text.Length > 0) sb.Append('\n').Append(text);
        if (obj.Props.Checkbox(DevSpace.Props.Archive)) sb.Append("\nArchivé : oui");

        DeckleAnytypeSource.Log.GestureCompleted("idea_text", Elapsed(started));
        return sb.ToString();
    }

    public async Task<string> DocumentOutlineAsync(string document, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        Loaded obj = await LoadAsync(document, DevSpace.Types.Document, withMarkdown: true, ct);

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: null);
        await AppendPropertiesAsync(sb, obj, DevSpace.Types.Document, ct);

        string body = obj.Markdown;
        int preamble = MarkdownBody.Clean(MarkdownBody.Preamble(body)).Length;
        if (preamble > 0) sb.Append($"\nPréambule : {preamble} car.");
        IReadOnlyList<MarkdownBody.Section> outline = MarkdownBody.Outline(body);
        foreach (MarkdownBody.Section s in outline)
            sb.Append('\n').Append('#', s.Level).Append(' ').Append(s.Heading).Append($" ({s.ContentChars} car.)");
        if (outline.Count == 0 && preamble == 0) sb.Append("\nCorps vide.");

        DeckleAnytypeSource.Log.GestureCompleted("document_outline", Elapsed(started));
        return sb.ToString();
    }

    public async Task<string> DocumentSectionAsync(string document, string? heading = null, CancellationToken ct = default)
    {
        var started = DateTime.UtcNow;
        Loaded obj = await LoadAsync(document, DevSpace.Types.Document, withMarkdown: true, ct);
        string body = obj.Markdown;

        var sb = new StringBuilder();
        AppendIdentity(sb, obj, done: null);

        string content;
        if (string.IsNullOrWhiteSpace(heading))
        {
            content = MarkdownBody.Preamble(body);
        }
        else if (MarkdownBody.TryReadSection(body, heading, out string section))
        {
            string wanted = MarkdownBody.Unescape(heading).Trim();
            MarkdownBody.Section found = MarkdownBody.Outline(body)
                .First(s => s.Heading.Equals(wanted, StringComparison.OrdinalIgnoreCase));
            sb.Append('\n').Append('#', found.Level).Append(' ').Append(found.Heading);
            content = section;
        }
        else
        {
            IReadOnlyList<string> present = MarkdownBody.HeadingTexts(body);
            throw new InvalidOperationException(
                $"Section « {heading} » introuvable dans {obj.Name}. Titres présents : "
                + (present.Count > 0 ? string.Join(", ", present.Select(h => $"« {h} »")) : "(aucun)") + ".");
        }

        string clean = MarkdownBody.Clean(content);
        sb.Append('\n').Append(clean.Length > 0 ? clean : "Section vide.");

        DeckleAnytypeSource.Log.GestureCompleted("document_section", Elapsed(started));
        return sb.ToString();
    }

    sealed record Loaded(string Id, string Name, AnytypeV2PropertyMap Props, JsonObject Root, string Markdown);

    async Task<Loaded> LoadAsync(string selector, string typeKey, bool withMarkdown, CancellationToken ct)
    {
        string id = await resolver.ResolveAsync(selector, [typeKey], NameMatch.Tolerant, ct);
        AnytypeV2ObjectDocument doc = await _reader.ReadAsync(
            id, new AnytypeV2ObjectReadOptions { Parts = AnytypeV2ObjectParts.Properties }, ct);
        var props = AnytypeV2PropertyMap.Of(doc);
        string name = props.Name.Length > 0 ? props.Name : "(sans titre)";

        string actual = doc.Body["type"]?.GetValue<string>() ?? "";
        if (actual.Length > 0 && actual != typeKey)
            throw new InvalidOperationException(
                $"{name} est un objet {actual}, pas {typeKey} : lis-le avec la lecture de son type.");

        string markdown = "";
        if (withMarkdown)
        {
            AnytypeV2ObjectDocument md = await _reader.ReadAsync(
                id, new AnytypeV2ObjectReadOptions { Markdown = true }, ct);
            markdown = MarkdownBody.DropTitle(md.Body["markdown"]?.GetValue<string>() ?? "", props.Name);
        }
        if (props.Name.Length == 0 && typeKey is DevSpace.Types.Idea or DevSpace.Types.Report)
        {
            markdown = MarkdownBody.DropSnippetHeader(markdown);
            string first = MarkdownBody.FirstLine(markdown);
            if (first.Length > 0)
            {
                name = first;
                markdown = MarkdownBody.DropTitle(markdown, first);
            }
        }
        return new Loaded(doc.Id ?? id, name, props, doc.Body, markdown);
    }

    static void AppendIdentity(StringBuilder sb, Loaded obj, bool? done) =>
        AppendIdentity(sb, obj.Id, obj.Name, done);

    static void AppendIdentity(StringBuilder sb, string id, string name, bool? done)
    {
        sb.Append("id : ").Append(id);
        sb.Append('\n');
        if (done is bool d) sb.Append(d ? "[x] " : "[ ] ");
        sb.Append(name);
    }

    async Task AppendPropertiesAsync(StringBuilder sb, Loaded obj, string typeKey, CancellationToken ct)
    {
        AnytypeV2PropertyMap props = obj.Props;
        foreach (PropertyDef def in DevSpace.PropertiesFor(typeKey))
        {
            if (def.Key == DevSpace.Props.Done) continue;
            if (def.Key == DevSpace.Props.Status && typeKey != DevSpace.Types.Project) continue;
            string? value = def.Format switch
            {
                "objects" => await NamesAsync(props.ObjectIds(def.Key), ct),
                "date" => props.Day(def.Key),
                "checkbox" => props.Checkbox(def.Key) ? "oui" : null,
                "number" => props.Number(def.Key),
                "select" => props.Select(def.Key),
                "multi_select" => JoinOrNull(props.Names(def.Key)),
                "files" => props.Count(def.Key) is > 0 and int n ? $"{n} fichier(s)" : null,
                _ => props.Text(def.Key),
            };
            AppendFact(sb, def.Label, value);
        }

        if (props.InBin) AppendFact(sb, "Corbeille", "oui");
    }

    static string? JoinOrNull(IReadOnlyList<string> names) => names.Count > 0 ? string.Join(", ", names) : null;
    Task<string?> NamesAsync(IReadOnlyList<string> ids, CancellationToken ct) =>
        LinkedNames.JoinAsync(_reader, ids, ct);

    static void AppendFact(StringBuilder sb, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) sb.Append('\n').Append(label).Append(" : ").Append(value.Trim());
    }

    static bool IsHeading(string line, string heading)
    {
        string t = line.TrimStart();
        return t.StartsWith("#", StringComparison.Ordinal)
            && MarkdownBody.Unescape(t.TrimStart('#').Trim()).Equals(heading, StringComparison.OrdinalIgnoreCase);
    }

    static double Elapsed(DateTime startUtc) => (DateTime.UtcNow - startUtc).TotalMilliseconds;
}
