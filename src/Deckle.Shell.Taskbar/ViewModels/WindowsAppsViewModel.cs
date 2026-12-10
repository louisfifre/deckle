using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Catalog;
using Deckle.Localization;
using Microsoft.UI.Dispatching;

namespace Deckle.Shell.Taskbar;

// The Windows apps page's state. Like the taskbar page's, every value is a
// setting: a change writes it and saves, and TaskbarCustomizer, which the App
// has observe the store, sends it to the engine in the app's process. The page
// only reads back how that ended.
public partial class WindowsAppsViewModel : ObservableObject
{
    // Raised so the composer re-reads the advisory; no binding reads it.
    public const string StatusPropertyName = "Status";

    private const string ProblemNotAppliedKey = "WindowsAppsPage_ProblemNotApplied";
    private const string ProblemContestedKey = "WindowsAppsPage_ProblemContested";
    private const string ProblemErrorKey = "WindowsAppsPage_ProblemError";
    private const string TransparencyOffKey = "WindowsAppsPage_TransparencyOff";

    private readonly TaskbarCustomizer _customizer;
    private readonly Func<bool> _transparencyEffectsOn;
    private bool _isSyncing;
    private DispatcherQueue? _dispatcher;

    [ObservableProperty]
    public partial WindowsAppBackground Background { get; set; }

    [ObservableProperty]
    public partial bool KeepBlurOnInactiveWindows { get; set; }

    public WindowsAppsViewModel()
        : this(TaskbarCustomizer.Instance, TransparencyEffectsOn)
    {
    }

    internal WindowsAppsViewModel(TaskbarCustomizer customizer, Func<bool> transparencyEffectsOn)
    {
        _customizer = customizer;
        _transparencyEffectsOn = transparencyEffectsOn;
        Load();
    }

    public void Load()
    {
        TaskbarSettings settings = TaskbarSettingsService.Instance.Current;
        _isSyncing = true;
        try
        {
            Background = settings.WindowsAppBackground;
            KeepBlurOnInactiveWindows = settings.KeepBlurOnInactiveWindows;
        }
        finally
        {
            _isSyncing = false;
        }
    }

    partial void OnBackgroundChanged(WindowsAppBackground value) => Write(settings => settings.WindowsAppBackground = value);
    partial void OnKeepBlurOnInactiveWindowsChanged(bool value) => Write(settings => settings.KeepBlurOnInactiveWindows = value);

    private void Write(Action<TaskbarSettings> change)
    {
        if (_isSyncing) return;
        change(TaskbarSettingsService.Instance.Current);
        TaskbarSettingsService.Instance.Save();
    }

    // The engine is the taskbar's: the same machines, the same line when it cannot run.
    public bool IsSupported => TaskbarPlatformGate.Current == TaskbarSupport.Supported;

    internal string? UnsupportedMessageKey => TaskbarPlatformGate.Current switch
    {
        TaskbarSupport.Supported => null,
        TaskbarSupport.UnsupportedArchitecture => "WindowsAppsPage_UnsupportedArchitecture",
        _ => "WindowsAppsPage_UnsupportedWindows",
    };

    public string? UnsupportedMessage =>
        UnsupportedMessageKey is { } key ? Loc.GetFromOptional(TaskbarSettingsModule.ResourceLibrary, key) : null;

    public IReadOnlyList<SettingDescriptor> Manifest =>
    [
        // A choice that decides whether a setting exists: what an inactive
        // window shows means nothing while each app keeps its own background.
        Setting.Mode<WindowsAppBackground>(
            "WindowsAppsPage_BackgroundCard",
            () => Background,
            value => Background = value,
            [
                (WindowsAppBackground.Native, "WindowsAppsPage_BackgroundDefault"),
                (WindowsAppBackground.Acrylic, "WindowsAppsPage_BackgroundAcrylic"),
            ],
            [
                Setting.Toggle(
                    "WindowsAppsPage_InactiveBlurCard",
                    () => KeepBlurOnInactiveWindows,
                    value => KeepBlurOnInactiveWindows = value,
                    visibleWhen: () => Background == WindowsAppBackground.Acrylic,
                    defaultValue: () => new TaskbarSettings().KeepBlurOnInactiveWindows),
            ],
            enabledWhen: () => IsSupported,
            defaultValue: () => new TaskbarSettings().WindowsAppBackground,
            advisory: BackgroundAdvisory),
    ];

    private string? BackgroundAdvisory() =>
        BackgroundMessageKey is { } key ? Loc.GetFromOptional(TaskbarSettingsModule.ResourceLibrary, key) : null;

    // The .resw key of the line under the card, or null when there is nothing
    // to say. Nothing is said while each app keeps its own background, nor
    // while the app is closed: the engine then has nothing to report. With
    // transparency effects off in Windows the engine does apply the rule, and
    // the brush shows a flat colour, so that is the line a person needs.
    internal string? BackgroundMessageKey
    {
        get
        {
            if (Background != WindowsAppBackground.Acrylic) return null;
            if (_customizer.Problems.TryGetValue(TaskbarPart.WindowsAppBackground, out TaskbarProblem problem))
            {
                return problem switch
                {
                    TaskbarProblem.NotApplied => ProblemNotAppliedKey,
                    TaskbarProblem.Contested => ProblemContestedKey,
                    _ => ProblemErrorKey,
                };
            }
            return _transparencyEffectsOn() ? null : TransparencyOffKey;
        }
    }

    // Windows' own switch (Settings, Personalisation, Colours, Transparency effects).
    private static bool TransparencyEffectsOn()
    {
        try { return new Windows.UI.ViewManagement.UISettings().AdvancedEffectsEnabled; }
        catch (Exception exception) when (exception is not OutOfMemoryException) { return true; }
    }

    /// <summary>
    /// Starts following what the engine says of the apps. The customizer is
    /// process-wide and outlives the page, so the page attaches on Loaded and
    /// detaches on Unloaded. The outcome changes on any thread and is raised on
    /// <paramref name="dispatcher"/>.
    /// </summary>
    public void AttachStatus(DispatcherQueue dispatcher)
    {
        if (_dispatcher is not null) return;
        _dispatcher = dispatcher;
        _customizer.ProblemsChanged += OnProblemsChanged;
        OnPropertyChanged(StatusPropertyName);
    }

    public void DetachStatus()
    {
        if (_dispatcher is null) return;
        _customizer.ProblemsChanged -= OnProblemsChanged;
        _dispatcher = null;
    }

    private void OnProblemsChanged()
    {
        DispatcherQueue? dispatcher = _dispatcher;
        if (dispatcher is null) return;
        if (dispatcher.HasThreadAccess) OnPropertyChanged(StatusPropertyName);
        else dispatcher.TryEnqueue(() => OnPropertyChanged(StatusPropertyName));
    }
}
