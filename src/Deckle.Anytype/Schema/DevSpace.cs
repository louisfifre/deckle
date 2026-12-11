using System;
using System.Collections.Generic;
using System.Linq;

namespace Deckle.Anytype;

public readonly record struct TagOption(string Key, string Name);

public sealed record PropertyDef(string Key, string Label, string Format, TagOption[]? Options = null);

// Properties are space-global in Anytype, so property keys live flat, not per type
public static class DevSpace
{
    public const string DevSpaceId =
        "bafyreiaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.aaaaaaaaaaa";

    public static class Types
    {
        public const string Epic     = "epic";
        public const string Project  = "project";
        public const string Task     = "task";
        public const string Report   = "report";
        public const string Idea     = "idea";
        public const string Document = "document";
        public const string Person   = "person";
        public const string Company  = "company";
    }

    public static class Props
    {
        public const string Tag               = "tag";

        public const string Status            = "status";
        public const string Priority          = "priority";
        public const string DoneDefinition    = "done_definition";
        public const string DueDate           = "due_date";
        public const string Archive           = "archive";

        public const string Done              = "done";

        public const string BudgetEstimated   = "budget_estimated";
        public const string BudgetActual      = "budget_actual";
        public const string EffortEstimated   = "effort_estimated";
        public const string EffortActual      = "effort_actual";
        public const string TimeEstimated     = "time_estimated";
        public const string TimeActual        = "time_actual";

        public const string TaskType          = "task_type";
        public const string Slot              = "slot";
        public const string Files             = "files";

        public const string DocumentType      = "document_type";
        public const string DocumentGlobal    = "document_global";
        public const string Version           = "version";

        public const string Role              = "role";
        public const string Email             = "email";
        public const string Phone             = "phone";
        public const string Website           = "website";
        public const string Address           = "address";

        public const string Epic              = "epic";
        public const string DependsOn         = "depends_on";
        public const string Projects          = "projects";
        public const string OrchestratedBy    = "orchestrated_by";
        public const string Tasks             = "tasks";
        public const string Documents         = "documents";
        public const string Contacts          = "contacts";
        public const string Company           = "company";
    }

    public static class Native
    {
        public const string CreatedDate = "created_date";
    }

    public static class Status
    {
        public const string Ready = "ready";
        public const string Doing = "doing";
        public const string Paused = "paused";
        public const string Dormant = "dormant";

        public static readonly TagOption[] All =
        [
            Opt(Props.Status, Ready),
            Opt(Props.Status, Doing),
            Opt(Props.Status, Paused),
            Opt(Props.Status, Dormant),
        ];

        public static string? Resolve(string nameOrKey) => ResolveOption(Props.Status, All, nameOrKey);
        public static string? NameFor(string? key) => NameOfOption(All, key);
    }

    public static class Priority
    {
        public static readonly TagOption[] All =
        [
            Opt(Props.Priority, "p_0"),
            Opt(Props.Priority, "p_1"),
            Opt(Props.Priority, "p_2"),
            Opt(Props.Priority, "p_3"),
            Opt(Props.Priority, "p_4"),
            Opt(Props.Priority, "p_5"),
        ];

        public static string KeyFor(int level)
        {
            if (level < 0 || level >= All.Length)
                throw new ArgumentOutOfRangeException(
                    nameof(level), level, "Priority level must be 0-5.");
            return All[level].Key;
        }

        public static int? LevelFor(string key)
        {
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Key, key, StringComparison.Ordinal))
                    return i;
            return null;
        }

        public static string? Resolve(string nameOrKey)
        {
            string? direct = ResolveOption(Props.Priority, All, nameOrKey);
            if (direct is not null) return direct;

            if (int.TryParse(nameOrKey, out int level) && level >= 0 && level < All.Length)
                return All[level].Key;

            return null;
        }

        public static string? NameFor(string? key) => NameOfOption(All, key);

        public static int? LevelForName(string? name)
        {
            if (name is null) return null;
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Name, name.Trim(), StringComparison.Ordinal))
                    return i;
            return null;
        }
    }

    public static class TaskType
    {
        public const string Orchestration = "orchestration";

        public static readonly TagOption[] All =
        [
            Opt(Props.TaskType, Orchestration),
            Opt(Props.TaskType, "research"),
            Opt(Props.TaskType, "production"),
            Opt(Props.TaskType, "organizing"),
            Opt(Props.TaskType, "exchange"),
            Opt(Props.TaskType, "management"),
            Opt(Props.TaskType, "monitoring"),
        ];

        public static string? Resolve(string nameOrKey) => ResolveOption(Props.TaskType, All, nameOrKey);
        public static string? NameFor(string? key) => NameOfOption(All, key);
    }

    public static class Slot
    {
        public static readonly string[] Keys = [Props.Slot];
        public static string Name => Label(Props.Slot);

        public const string Default = "cap";

        public static readonly TagOption[] All =
        [
            Opt(Props.Slot, "cap"),
            Opt(Props.Slot, "passion"),
            Opt(Props.Slot, "training"),
        ];

        public static string? Resolve(string nameOrKey) => ResolveOption(Props.Slot, All, nameOrKey);
        public static string? NameFor(string? key) => NameOfOption(All, key);
    }

    public static class DocumentType
    {
        public static readonly TagOption[] All =
        [
            Opt(Props.DocumentType, "tip"),
            Opt(Props.DocumentType, "nomenclature"),
            Opt(Props.DocumentType, "reference"),
            Opt(Props.DocumentType, "specification"),
            Opt(Props.DocumentType, "instructions"),
            Opt(Props.DocumentType, "research_note"),
            Opt(Props.DocumentType, "architecture"),
            Opt(Props.DocumentType, "resume"),
            Opt(Props.DocumentType, "proposal"),
            Opt(Props.DocumentType, "minutes"),
            Opt(Props.DocumentType, "procedure"),
        ];

        public static string? Resolve(string nameOrKey) => ResolveOption(Props.DocumentType, All, nameOrKey);
        public static string? NameFor(string? key) => NameOfOption(All, key);
    }

    public static class Role
    {
        public static readonly string[] Keys = [Props.Role];
        public static string Name => Label(Props.Role);

        public static readonly TagOption[] All =
        [
            Opt(Props.Role, "administrative"),
            Opt(Props.Role, "decision"),
            Opt(Props.Role, "finance"),
            Opt(Props.Role, "product"),
            Opt(Props.Role, "technical"),
        ];

        public static string? Resolve(string nameOrKey) => ResolveOption(Props.Role, All, nameOrKey);
        public static string? NameFor(string? key) => NameOfOption(All, key);
    }

    static readonly PropertyDef[] EpicProps =
    [
        new(Props.Status, Label(Props.Status), "select", Status.All),
        new(Props.Priority, Label(Props.Priority), "select", Priority.All),
        new(Props.DoneDefinition, Label(Props.DoneDefinition), "text"),
        new(Props.BudgetEstimated, Label(Props.BudgetEstimated), "number"),
        new(Props.BudgetActual, Label(Props.BudgetActual), "number"),
        new(Props.EffortEstimated, Label(Props.EffortEstimated), "number"),
        new(Props.EffortActual, Label(Props.EffortActual), "number"),
        new(Props.Documents, Label(Props.Documents), "objects"),
        new(Props.Archive, Label(Props.Archive), "checkbox"),
    ];

    static readonly PropertyDef[] ProjectProps =
    [
        new(Props.Status, Label(Props.Status), "select", Status.All),
        new(Props.Priority, Label(Props.Priority), "select", Priority.All),
        new(Props.DoneDefinition, Label(Props.DoneDefinition), "text"),
        new(Props.DueDate, Label(Props.DueDate), "date"),
        new(Props.BudgetEstimated, Label(Props.BudgetEstimated), "number"),
        new(Props.BudgetActual, Label(Props.BudgetActual), "number"),
        new(Props.EffortEstimated, Label(Props.EffortEstimated), "number"),
        new(Props.EffortActual, Label(Props.EffortActual), "number"),
        new(Props.Epic, Label(Props.Epic), "objects"),
        new(Props.DependsOn, Label(Props.DependsOn), "objects"),
        new(Props.Documents, Label(Props.Documents), "objects"),
        new(Props.Contacts, Label(Props.Contacts), "objects"),
        new(Props.Archive, Label(Props.Archive), "checkbox"),
    ];

    static readonly PropertyDef[] TaskProps =
    [
        // Anytype refuses (403) to rename its native 'done' option, in the app and through the API
        new(Props.Done, Label(Props.Done), "checkbox"),
        new(Props.TaskType, Label(Props.TaskType), "select", TaskType.All),
        new(Props.Priority, Label(Props.Priority), "select", Priority.All),
        new(Props.DueDate, Label(Props.DueDate), "date"),
        new(Props.Slot, Label(Props.Slot), "select", Slot.All),
        new(Props.DoneDefinition, Label(Props.DoneDefinition), "text"),
        new(Props.Projects, Label(Props.Projects), "objects"),
        new(Props.OrchestratedBy, Label(Props.OrchestratedBy), "objects"),
        new(Props.Documents, Label(Props.Documents), "objects"),
        new(Props.Contacts, Label(Props.Contacts), "objects"),
        new(Props.TimeEstimated, Label(Props.TimeEstimated), "number"),
        new(Props.TimeActual, Label(Props.TimeActual), "number"),
        new(Props.Files, Label(Props.Files), "files"),
        new(Props.Status, Label(Props.Status), "select", Status.All),
        new(Props.Archive, Label(Props.Archive), "checkbox"),
    ];

    static readonly PropertyDef[] ReportProps =
    [
        new(Props.Tasks, Label(Props.Tasks), "objects"),
        new(Props.Contacts, Label(Props.Contacts), "objects"),
        new(Props.Archive, Label(Props.Archive), "checkbox"),
    ];

    static readonly PropertyDef[] IdeaProps =
    [
        new(Props.Documents, Label(Props.Documents), "objects"),
        new(Props.Archive, Label(Props.Archive), "checkbox"),
    ];

    static readonly PropertyDef[] DocumentProps =
    [
        new(Props.DocumentType, Label(Props.DocumentType), "select", DocumentType.All),
        new(Props.DocumentGlobal, Label(Props.DocumentGlobal), "checkbox"),
        new(Props.Version, Label(Props.Version), "text"),
        new(Props.Archive, Label(Props.Archive), "checkbox"),
    ];

    static readonly PropertyDef[] PersonProps =
    [
        new(Props.Company, Label(Props.Company), "objects"),
        new(Props.Role, Label(Props.Role), "select", Role.All),
        new(Props.Email, Label(Props.Email), "email"),
        new(Props.Phone, Label(Props.Phone), "phone"),
        new(Props.Website, Label(Props.Website), "url"),
        new(Props.Address, Label(Props.Address), "text"),
        new(Props.Archive, Label(Props.Archive), "checkbox"),
    ];

    static readonly PropertyDef[] CompanyProps =
    [
        new(Props.Email, Label(Props.Email), "email"),
        new(Props.Phone, Label(Props.Phone), "phone"),
        new(Props.Website, Label(Props.Website), "url"),
        new(Props.Address, Label(Props.Address), "text"),
        new(Props.Archive, Label(Props.Archive), "checkbox"),
    ];

    static readonly PropertyDef[] NoProps = [];

    public static IReadOnlyList<PropertyDef> PropertiesFor(string typeKey) => typeKey switch
    {
        Types.Epic     => EpicProps,
        Types.Project  => ProjectProps,
        Types.Task     => TaskProps,
        Types.Report   => ReportProps,
        Types.Idea     => IdeaProps,
        Types.Document => DocumentProps,
        Types.Person   => PersonProps,
        Types.Company  => CompanyProps,
        _              => NoProps,
    };

    public static IReadOnlyList<string> TypeKeys { get; } =
    [
        Types.Epic, Types.Project, Types.Task, Types.Report,
        Types.Idea, Types.Document, Types.Person, Types.Company,
    ];

    public static bool TryResolveProperty(string typeKey, string nameOrKey, out string key, out string format)
    {
        foreach (PropertyDef def in PropertiesFor(typeKey))
        {
            if (string.Equals(def.Key, nameOrKey, StringComparison.Ordinal) ||
                PmTerms.IsPropertyName(def.Key, nameOrKey))
            {
                key = def.Key;
                format = def.Format;
                return true;
            }
        }

        key = "";
        format = "";
        return false;
    }

    public static string? PropertyLabel(string key)
    {
        foreach (PropertyDef def in AllProps())
            if (string.Equals(def.Key, key, StringComparison.Ordinal))
                return def.Label;
        return null;
    }

    public static string? TagName(string tagKey)
    {
        foreach (PropertyDef def in AllProps())
            if (def.Options is { } options)
            {
                string? name = NameOfOption(options, tagKey);
                if (name is not null) return name;
            }
        return null;
    }

    public static string ResolveTag(string propKey, string nameOrKey)
    {
        TagOption[]? options = OptionsForProperty(propKey);
        if (options is null)
            throw new InvalidOperationException(
                $"« {propKey} » n'a pas de vocabulaire figé : ses options doivent être " +
                "résolues sur l'espace, pas via DevSpace.ResolveTag.");

        string? key = ResolveOption(propKey, options, nameOrKey);
        if (key is not null) return key;

        string valid = string.Join(", ", options.Select(o => $"{o.Name} ({o.Key})"));
        throw new ArgumentException(
            $"Valeur « {nameOrKey} » inconnue pour « {propKey} ». Options : {valid}.",
            nameof(nameOrKey));
    }

    public static bool HasFrozenVocabulary(string propKey) =>
        OptionsForProperty(propKey) is not null;

    static string Label(string propKey) => PmTerms.Display.PropertyName(propKey);

    static TagOption Opt(string propKey, string optionKey) =>
        new(optionKey, PmTerms.Display.OptionName(propKey, optionKey));

    static IEnumerable<PropertyDef> AllProps()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (PropertyDef[] table in
            new[] { EpicProps, ProjectProps, TaskProps, ReportProps, IdeaProps, DocumentProps,
                    PersonProps, CompanyProps })
            foreach (PropertyDef def in table)
                if (seen.Add(def.Key))
                    yield return def;
    }

    static TagOption[]? OptionsForProperty(string propKey)
    {
        foreach (PropertyDef def in AllProps())
            if (string.Equals(def.Key, propKey, StringComparison.Ordinal) && def.Options is { } options)
                return options;
        return null;
    }

    static string? ResolveOption(string propKey, TagOption[] options, string nameOrKey)
    {
        if (string.IsNullOrWhiteSpace(nameOrKey)) return null;
        foreach (TagOption option in options)
            if (string.Equals(option.Key, nameOrKey, StringComparison.Ordinal) ||
                PmTerms.IsOptionName(propKey, option.Key, nameOrKey))
                return option.Key;
        return null;
    }

    static string? NameOfOption(TagOption[] options, string? key)
    {
        if (key is null) return null;
        foreach (TagOption option in options)
            if (string.Equals(option.Key, key, StringComparison.Ordinal))
                return option.Name;
        return null;
    }
}
