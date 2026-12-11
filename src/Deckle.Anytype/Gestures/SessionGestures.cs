using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using Deckle.Anytype;

namespace Deckle.Anytype;

public sealed class SessionGestures(
    AnytypeApiClient api,
    NameResolver resolver,
    AnytypeV2Client v2,
    TimeProvider? time = null)
{
    readonly AnytypeApiClient _api = api;
    readonly NameResolver _resolver = resolver;
    readonly AnytypeV2ObjectReader _reader = new(v2);
    readonly AnytypeV2Writer _writer = new(v2);
    readonly AnytypeV2Searcher _searcher = new(v2);
    readonly TimeProvider _time = time ?? TimeProvider.System;

    public async Task<string> OpenReportAsync(string task, CancellationToken ct = default)
    {
        long t0 = Stopwatch.GetTimestamp();

        string taskId = AnytypeObjectId.Require(task, "task");

        AnytypeV2ObjectDocument taskDoc = await _reader.ReadAsync(
            taskId, new AnytypeV2ObjectReadOptions { Parts = AnytypeV2ObjectParts.Properties }, ct);
        var taskProps = AnytypeV2PropertyMap.Of(taskDoc);
        string taskName = taskProps.Name.Length > 0 ? taskProps.Name : "(sans titre)";

        string actual = taskDoc.Body["type"]?.GetValue<string>() ?? "";
        if (actual.Length > 0 && actual != DevSpace.Types.Task)
            throw new InvalidOperationException(
                $"{taskName} est un objet {actual}, pas une tâche : un rapport s'ouvre sur une tâche.");

        string project;
        try
        {
            project = await LinkedNames.JoinAsync(
                _reader, taskProps.ObjectIds(DevSpace.Props.Projects), ct) ?? "—";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            project = "(projet non lu)";
        }

        string today = Today();
        var reportPayload = new JsonObject
        {
            ["type"] = DevSpace.Types.Report,
            ["markdown"] = $"# Journal {today}",
            ["properties"] = new JsonObject
            {
                [DevSpace.Props.Tasks] = new JsonArray(taskId),
            },
        };

        AnytypeV2WriteReceipt receipt = await _writer.CreateObjectAsync(reportPayload, ct: ct);
        string reportId = receipt.Body?["id"] is JsonValue idValue && idValue.TryGetValue(out string? created)
            && !string.IsNullOrEmpty(created)
                ? created
                : throw new InvalidOperationException("Le rapport créé n'a pas d'id.");

        DeckleAnytypeSource.Log.SessionStarted();
        DeckleAnytypeSource.Log.SessionReportCreated(reportId);

        DeckleAnytypeSource.Log.GestureCompleted("open_report", Elapsed(t0));
        return $"report_id : {reportId}\n{taskName} · {project}";
    }

    public async Task<string> LogAsync(
        string line, string reportSelector, CancellationToken ct = default)
    {
        long t0 = Stopwatch.GetTimestamp();

        string reportId = AnytypeObjectId.Require(reportSelector, "report");

        using var _ = await _api.AcquireWriteScopeAsync("session_log", reportId, ct);

        AnytypeV2ObjectDocument report = await _reader.ReadAsync(
            reportId,
            new AnytypeV2ObjectReadOptions { Outline = true, Parts = AnytypeV2ObjectParts.Properties },
            ct);

        bool hasBody = report.Outline is { Count: > 0 };

        // Markdown drops trailing blank lines: a spacer paragraph must hold a no-break space
        string stamp = _time.GetLocalNow().ToString(MarkdownBody.JournalStampFormat, CultureInfo.InvariantCulture);
        string entry = $"{stamp}\n\n{MarkdownBody.PrepareForWrite(line.Trim())}\n\n{EntrySpacer}";

        if (HasEntry(report.Outline)) entry = $"---\n\n{entry}";

        string markdown = hasBody
            ? entry
            : $"# Journal {Today()}\n\n{entry}";

        await _writer.ApplyObjectOpsAsync(
            reportId,
            [AnytypeV2BlockOps.InsertMarkdown(AnytypeV2Placement.End, markdown)],
            ct: ct);

        DeckleAnytypeSource.Log.GestureCompleted("session_log", Elapsed(t0));
        return "Noté.";
    }

    public async Task<string> CloseReportAsync(
        string reportSelector, string summary, IReadOnlyList<string>? done = null,
        double? correctedHours = null, CancellationToken ct = default)
    {
        long t0 = Stopwatch.GetTimestamp();

        string reportId = AnytypeObjectId.Require(reportSelector, "report");
        if (string.IsNullOrWhiteSpace(summary))
            throw new ArgumentException(
                "L'entrée de clôture ne peut pas être vide : dis ce qui est fait, ce qui reste et par quoi reprendre.",
                nameof(summary));
        if (correctedHours is double c && (c < 0 || double.IsNaN(c) || double.IsInfinity(c)))
            throw new ArgumentException($"Temps corrigé « {correctedHours} » refusé : un nombre d'heures positif.", nameof(correctedHours));

        AnytypeV2ObjectDocument report = await _reader.ReadAsync(
            reportId, new AnytypeV2ObjectReadOptions { Parts = AnytypeV2ObjectParts.Properties }, ct);
        string actual = report.Body["type"]?.GetValue<string>() ?? "";
        if (actual.Length > 0 && actual != DevSpace.Types.Report)
            throw new InvalidOperationException($"{reportId} est un objet {actual}, pas un rapport : seul un rapport se clôt.");
        IReadOnlyList<string> taskIds = AnytypeV2PropertyMap.Of(report).ObjectIds(DevSpace.Props.Tasks);

        var toTick = new List<string>();
        foreach (string selector in done ?? [])
        {
            string id = await _resolver.ResolveAsync(selector, [DevSpace.Types.Task], NameMatch.Exact, ct);
            if (!taskIds.Contains(id))
                throw new InvalidOperationException(
                    $"« {selector} » n'est pas une tâche de ce rapport : lie-la d'abord (link), puis clos. Rien n'a été écrit.");
            if (!toTick.Contains(id)) toTick.Add(id);
        }

        AnytypeV2ObjectDocument md = await _reader.ReadAsync(
            reportId, new AnytypeV2ObjectReadOptions { Markdown = true }, ct);
        var entries = ReportTime.Entries(md.Body["markdown"]?.GetValue<string>() ?? "").ToList();
        DateTime now = _time.GetLocalNow().DateTime;
        entries.Add(new ReportTime.Entry(now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMinute)), summary));
        double hours = correctedHours ?? ReportTime.TotalHours(entries);

        await LogAsync(ReportTime.ClosingLine(hours, summary, correctedHours is not null), reportId, ct);

        foreach (string id in toTick)
            await _api.UpdateObjectAsync(id, new JsonObject
            {
                ["properties"] = new JsonArray(new JsonObject { ["key"] = DevSpace.Props.Done, ["checkbox"] = true }),
            }, ct);

        var lines = new List<string>
        {
            $"Rapport clos : temps réel {ReportTime.Format(hours)} h"
                + (correctedHours is not null ? " (corrigé)" : $" sur {entries.Count} entrée(s)") + ".",
        };
        foreach (string taskId in taskIds)
        {
            double taskHours = await TaskRealHoursAsync(taskId, reportId, hours, taskIds.Count, ct);
            await _api.UpdateObjectAsync(taskId, new JsonObject
            {
                ["properties"] = new JsonArray(new JsonObject { ["key"] = DevSpace.Props.TimeActual, ["number"] = taskHours }),
            }, ct);
            string name = await TaskNameAsync(taskId, ct);
            lines.Add($"{(toTick.Contains(taskId) ? "[x]" : "[ ]")} {name} · temps réel {ReportTime.Format(taskHours)} h");
        }

        DeckleAnytypeSource.Log.GestureCompleted("close_report", Elapsed(t0));
        return string.Join('\n', lines);
    }

    async Task<double> TaskRealHoursAsync(
        string taskId, string closingId, double closingHours, int closingShare, CancellationToken ct)
    {
        IReadOnlyList<AnytypeV2SearchRow> reports = await _searcher.SearchAllAsync(
            new AnytypeV2SearchRequest
            {
                Type = DevSpace.Types.Report,
                Filters = [AnytypeV2SearchFilter.In(DevSpace.Props.Tasks, [taskId])],
                Fields = [DevSpace.Props.Tasks],
            }, ct);

        double total = 0;
        bool sawClosing = false;
        foreach (AnytypeV2SearchRow r in reports)
        {
            int share = Math.Max(1, r.Properties.ObjectIds(DevSpace.Props.Tasks).Count);
            double? recorded;
            if (r.Id == closingId)
            {
                recorded = closingHours;
                sawClosing = true;
            }
            else
            {
                AnytypeV2ObjectDocument md = await _reader.ReadAsync(
                    r.Id, new AnytypeV2ObjectReadOptions { Markdown = true }, ct);
                recorded = ReportTime.RecordedHours(ReportTime.Entries(md.Body["markdown"]?.GetValue<string>() ?? ""));
            }
            if (recorded is double h) total += h / share;
        }
        if (!sawClosing) total += closingHours / closingShare;
        return Math.Round(total, 2);
    }

    async Task<string> TaskNameAsync(string taskId, CancellationToken ct)
    {
        AnytypeV2ObjectDocument doc = await _reader.ReadAsync(
            taskId, new AnytypeV2ObjectReadOptions { Parts = AnytypeV2ObjectParts.Properties }, ct);
        string name = AnytypeV2PropertyMap.Of(doc).Name;
        return name.Length > 0 ? name : taskId;
    }

    public async Task<string> TouchTaskAsync(
        string report, string task, CancellationToken ct = default)
    {
        long t0 = Stopwatch.GetTimestamp();

        string reportId = await _resolver.ResolveAsync(
            report, new[] { DevSpace.Types.Report }, NameMatch.Exact, ct);
        string taskId = await _resolver.ResolveAsync(
            task, new[] { DevSpace.Types.Task }, NameMatch.Exact, ct);
        JsonObject taskObj = await _api.GetObjectAsync(taskId, ct);

        await AppendTaskToReportAsync(reportId, taskId, ct);

        DeckleAnytypeSource.Log.GestureCompleted("session_touch", Elapsed(t0));
        return $"Tâche « {DisplayName(taskObj)} » liée au rapport courant.";
    }

    async Task AppendTaskToReportAsync(string reportId, string taskId, CancellationToken ct)
    {
        using var _ = await _api.AcquireWriteScopeAsync("session_touch", reportId, ct);
        JsonObject report = await _api.GetObjectAsync(reportId, ct);

        var ids = ReadObjectIds(report, DevSpace.Props.Tasks).ToList();
        if (ids.Contains(taskId)) return;
        ids.Add(taskId);

        var payload = new JsonObject
        {
            ["properties"] = new JsonArray(ObjectsProp(DevSpace.Props.Tasks, ids)),
        };
        await _api.UpdateObjectAsync(reportId, payload, ct);
    }

    static JsonObject? FindProp(JsonObject obj, string key)
    {
        if (obj["properties"] is not JsonArray props) return null;
        foreach (var node in props)
            if (node is JsonObject p && p["key"]?.GetValue<string>() == key)
                return p;
        return null;
    }

    static IReadOnlyList<string> ReadObjectIds(JsonObject obj, string key)
    {
        if (FindProp(obj, key)?["objects"] is not JsonArray arr) return Array.Empty<string>();
        var ids = new List<string>(arr.Count);
        foreach (var n in arr)
        {
            string? id = n is JsonObject o ? o["id"]?.GetValue<string>() : n?.GetValue<string>();
            if (!string.IsNullOrEmpty(id)) ids.Add(id);
        }
        return ids;
    }

    static JsonObject ObjectsProp(string key, IReadOnlyList<string> ids)
    {
        var arr = new JsonArray();
        foreach (string id in ids) arr.Add(JsonValue.Create(id));
        return new JsonObject { ["key"] = key, ["objects"] = arr };
    }

    const string EntrySpacer = " ";

    static bool HasEntry(JsonArray? outline) =>
        outline is not null
        && outline.Any(block =>
            block?["type"] is not JsonValue type
            || !type.TryGetValue(out string? name)
            || name?.StartsWith("heading", StringComparison.Ordinal) != true);

    string Today() =>
        _time.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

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

    static double Elapsed(long t0) =>
        Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
}
