using Deckle.Catalog;
using Microsoft.UI.Xaml.Controls;
using Xunit;

namespace Deckle.Shell.Taskbar.Tests;

// The Windows apps page's card against the isolated data root, with a
// customizer whose engine is a fake. The wording is not under test, the .resw
// key is.
[Trait("Category", "integration")]
[Collection(TaskbarProfileCollection.Name)]
public sealed class WindowsAppsViewModelTests : IDisposable
{
    private sealed class SilentEngine : ITaskbarEngine
    {
        public bool IsConnected => false;
        public bool HeldOff { get; set; }
        public event Action<NativeMessage>? MessageReceived;
        public event Action? Disconnected;
        public InjectionResult Start() => InjectionResult.Failed("find_process", 0);
        public InjectionResult Inject(string trigger) => InjectionResult.Failed("find_process", 0);
        public void LookNow() { }
        public Task<bool> SendAsync(string json, CancellationToken cancellation = default) => Task.FromResult(false);
        public Task<bool> StopEngineAsync() => Task.FromResult(false);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public void Report(NativeMessage message) => MessageReceived?.Invoke(message);
        public void Leave() => Disconnected?.Invoke();
    }

    private bool _transparencyEffectsOn = true;

    public WindowsAppsViewModelTests() => Reset();

    public void Dispose() => Reset();

    private static void Reset()
    {
        TaskbarSettings settings = TaskbarSettingsService.Instance.Current;
        settings.WindowsAppBackground = WindowsAppBackground.Native;
        settings.KeepBlurOnInactiveWindows = true;
    }

    private WindowsAppsViewModel ViewModel(TaskbarCustomizer? customizer = null) => new(
        customizer ?? new TaskbarCustomizer(() => new TaskbarSettings(), () => true,
            _ => throw new FileNotFoundException("no engine in this test"), support: TaskbarSupport.Supported),
        () => _transparencyEffectsOn);

    [Fact]
    public void TheBackgroundIsAChoiceWhoseSwitchShowsUnderAcrylicOnly()
    {
        WindowsAppsViewModel viewModel = ViewModel();
        SettingDescriptor mode = Assert.Single(viewModel.Manifest);
        SettingDescriptor keepBlur = Assert.Single(((ModeArgs)mode.Args!).Children);
        Assert.Equal(WindowsAppBackground.Native, mode.Default!());
        Assert.Equal(true, keepBlur.Default!());
        Assert.False(keepBlur.VisibleWhen!());

        mode.SetValue(WindowsAppBackground.Acrylic);
        keepBlur.SetValue(false);

        Assert.True(keepBlur.VisibleWhen!());
        TaskbarSettings saved = TaskbarSettingsService.Instance.Current;
        Assert.Equal(WindowsAppBackground.Acrylic, saved.WindowsAppBackground);
        Assert.False(saved.KeepBlurOnInactiveWindows);
    }

    [Fact]
    public void ALoadReadsTheSettingsWithoutWritingThemBack()
    {
        TaskbarSettings settings = TaskbarSettingsService.Instance.Current;
        settings.WindowsAppBackground = WindowsAppBackground.Acrylic;
        settings.KeepBlurOnInactiveWindows = false;

        WindowsAppsViewModel viewModel = ViewModel();

        Assert.Equal(WindowsAppBackground.Acrylic, viewModel.Background);
        Assert.False(viewModel.KeepBlurOnInactiveWindows);
    }

    // Nothing is said while each app keeps its own background, whatever Windows'
    // transparency switch says; under Acrylic the switch being off is the line.
    [Fact]
    public void TransparencyEffectsTurnedOffInWindowsIsSaidUnderAcrylicOnly()
    {
        _transparencyEffectsOn = false;
        WindowsAppsViewModel viewModel = ViewModel();
        Assert.Null(viewModel.BackgroundMessageKey);

        viewModel.Background = WindowsAppBackground.Acrylic;
        Assert.Equal("WindowsAppsPage_TransparencyOff", viewModel.BackgroundMessageKey);

        _transparencyEffectsOn = true;
        Assert.Null(viewModel.BackgroundMessageKey);
    }

    // What the engine says of the rule comes before Windows' switch: a page the
    // engine cannot find is not fixed by turning transparency on.
    [Fact]
    public async Task ARuleTheEngineCouldNotApplyIsSaidOnTheCard()
    {
        var settings = new TaskbarSettings { WindowsAppBackground = WindowsAppBackground.Acrylic };
        var engine = new SilentEngine();
        var customizer = new TaskbarCustomizer(() => settings, () => true, _ => engine, support: TaskbarSupport.Supported);
        await customizer.ReconcileAsync("startup");
        WindowsAppsViewModel viewModel = ViewModel(customizer);
        viewModel.Background = WindowsAppBackground.Acrylic;
        _transparencyEffectsOn = false;

        engine.Report(new NativeStatus(1, true,
            [new NativeRuleState(TaskbarDocumentBuilder.SettingsAppBackgroundId, "never_matched", 0, 0, 0, 0, "")], [], []));

        Assert.Equal("WindowsAppsPage_ProblemNotApplied", viewModel.BackgroundMessageKey);
    }

    // The shell navigates by resolving PageTag to a type, and reads the node's
    // label from this module's resources under a key of its own: the default
    // key is the Taskbar node's.
    [Fact]
    public void TheNodeIsItsOwnInTheRailAndItsPageTagResolves()
    {
        SettingsModuleDescriptor descriptor = WindowsAppsSettingsModule.Describe(order: 590);

        Type? page = Type.GetType(descriptor.PageTag);

        Assert.Equal(typeof(WindowsAppsPage), page);
        Assert.True(typeof(Page).IsAssignableFrom(page));
        Assert.Null(descriptor.ParentId);
        Assert.NotEqual(TaskbarSettingsModule.ModuleId, descriptor.Id);
        Assert.NotEqual(TaskbarSettingsModule.Describe(order: 580).LabelKey, descriptor.LabelKey);
        Assert.Equal(TaskbarSettingsModule.ResourceLibrary, descriptor.OwningAssembly);
    }
}
