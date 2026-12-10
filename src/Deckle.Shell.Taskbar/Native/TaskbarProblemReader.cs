namespace Deckle.Shell.Taskbar;

// Turns the engine's status into the few things the page says. The engine
// reports each rule and behavior by id (see TaskbarDocumentBuilder) with a
// state (see NativeRuleState); the ids map to the part of the page that asked
// for them, the worst state of a part wins, and a state that is only a
// passing one (pending) or a quiet one (applied, idle) says nothing.
internal static class TaskbarProblemReader
{
    /// <summary>The part an engine id belongs to, or null for an id Deckle does not know.</summary>
    public static TaskbarPart? PartOf(string id) => id switch
    {
        _ when id.StartsWith("background.", StringComparison.Ordinal) => TaskbarPart.Background,
        _ when id.StartsWith("tray.", StringComparison.Ordinal) => TaskbarPart.CompactTray,
        _ when id.StartsWith("quickSettings.", StringComparison.Ordinal) => TaskbarPart.CompactTray,
        _ when id.StartsWith("taskButtons.", StringComparison.Ordinal) => TaskbarPart.CompactTaskButtons,
        _ when id.StartsWith("clock.", StringComparison.Ordinal) || id == "clock" => TaskbarPart.CompactClock,
        _ when id.StartsWith("thumbnails.", StringComparison.Ordinal) => TaskbarPart.Thumbnails,
        "startMenuHeight" => TaskbarPart.StartMenuHeight,
        "startMenuWidth" => TaskbarPart.StartMenuWidth,
        _ when id.StartsWith("windowsApps.", StringComparison.Ordinal) => TaskbarPart.WindowsAppBackground,
        _ => null,
    };

    /// <summary>The problem a rule state stands for; null when it is not one.</summary>
    public static TaskbarProblem? ProblemOf(string state) => state switch
    {
        "never_matched" => TaskbarProblem.NotApplied,
        "contested" => TaskbarProblem.Contested,
        "error" => TaskbarProblem.Error,
        _ => null,
    };

    /// <summary>The parts the customization asks for.</summary>
    public static IReadOnlyList<TaskbarPart> WantedParts(TaskbarCustomization wanted)
    {
        var parts = new List<TaskbarPart>();
        if (wanted.Background != TaskbarBackground.Native) parts.Add(TaskbarPart.Background);
        if (wanted.BarThickness is not null) parts.Add(TaskbarPart.BarThickness);
        if (wanted.TrayIconPitch is not null || wanted.TightenQuickSettings) parts.Add(TaskbarPart.CompactTray);
        if (wanted.TaskButtonPitch is not null) parts.Add(TaskbarPart.CompactTaskButtons);
        if (wanted.Clock is not null || wanted.TightenClockButton) parts.Add(TaskbarPart.CompactClock);
        if (wanted.Thumbnails is not null) parts.Add(TaskbarPart.Thumbnails);
        if (wanted.StartMenu is { FullHeight: true }) parts.Add(TaskbarPart.StartMenuHeight);
        if (wanted.StartMenu?.Width is not null) parts.Add(TaskbarPart.StartMenuWidth);
        if (wanted.WindowsApps is not null) parts.Add(TaskbarPart.WindowsAppBackground);
        return parts;
    }

    /// <summary>
    /// What is wrong with the parts asked for. An unavailable process (no
    /// engine to ask) puts its parts in error; otherwise the status decides,
    /// and no status yet says nothing. The thickness and the thumbnails' size
    /// are no rule, so they have no status line: <paramref name="barThickness"/>
    /// and <paramref name="thumbnails"/> are what the customizer learned of each
    /// (the function's lookup, the engine's word on the patch). An app that is
    /// not running has no status and is no problem: its part waits for it.
    /// </summary>
    public static IReadOnlyDictionary<TaskbarPart, TaskbarProblem> Read(
        TaskbarCustomization wanted,
        NativeStatus? explorer, bool explorerUnavailable,
        NativeStatus? startMenu, bool startMenuUnavailable,
        TaskbarProblem? barThickness = null, TaskbarProblem? thumbnails = null,
        NativeStatus? settingsApp = null, bool settingsAppUnavailable = false)
    {
        var problems = new Dictionary<TaskbarPart, TaskbarProblem>();
        foreach (TaskbarPart part in WantedParts(wanted))
        {
            bool unavailable = part.IsWindowsApp() ? settingsAppUnavailable
                : part.IsStartMenu() ? startMenuUnavailable
                : explorerUnavailable;
            if (unavailable) problems[part] = TaskbarProblem.Error;
        }
        if (wanted.BarThickness is not null && barThickness is { } thickness && !problems.ContainsKey(TaskbarPart.BarThickness))
            problems[TaskbarPart.BarThickness] = thickness;
        if (wanted.Thumbnails is not null && thumbnails is { } thumbnail && !problems.ContainsKey(TaskbarPart.Thumbnails))
            problems[TaskbarPart.Thumbnails] = thumbnail;

        AddFrom(problems, wanted, explorer);
        AddFrom(problems, wanted, startMenu);
        AddFrom(problems, wanted, settingsApp);
        return problems;
    }

    private static void AddFrom(Dictionary<TaskbarPart, TaskbarProblem> problems, TaskbarCustomization wanted, NativeStatus? status)
    {
        if (status is null) return;

        IReadOnlyList<TaskbarPart> asked = WantedParts(wanted);
        HashSet<string> optional = TaskbarDocumentBuilder.Rules(wanted)
            .Where(rule => rule.Optional).Select(rule => rule.Id).ToHashSet(StringComparer.Ordinal);
        foreach (NativeRuleState state in status.Rules.Concat(status.Behaviors))
        {
            if (PartOf(state.Id) is not { } part || !asked.Contains(part)) continue;
            if (ProblemOf(state.State) is not { } problem) continue;
            // An element that is only there now and then may well be absent.
            if (problem == TaskbarProblem.NotApplied && optional.Contains(state.Id)) continue;
            if (!problems.TryGetValue(part, out TaskbarProblem known) || problem > known) problems[part] = problem;
        }
    }
}
