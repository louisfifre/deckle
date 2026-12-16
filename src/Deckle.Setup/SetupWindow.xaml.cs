using System;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.Graphics;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Shell.WindowChrome;
using Deckle.Localization;

namespace Deckle.Setup;

public sealed partial class SetupWindow : Window
{
    private readonly TaskCompletionSource<bool> _completion = new();

    public SetupContext Context { get; }

    public Task<bool> Completion => _completion.Task;

    public Frame Body => ContentFrame;

    public event Action? NextRequested;
    public event Action? BackRequested;

    public SetupWindow() : this(null) { }

    public SetupWindow(SetupContext? context)
    {
        InitializeComponent();
        Context = context ?? new SetupContext
        {
            SelectedModules = Deckle.Modules.ModulePresence.Choice
                ?? Deckle.Modules.ModuleRegistry.Modules
                    .Select(m => m.Id)
                    .ToHashSet(StringComparer.Ordinal),
        };

        SystemBackdrop = new MicaBackdrop();

        Nav.IsPaneVisible = IsWizard;

        ConfigureWindow();

        Closed += OnWindowClosed;
        DeckleSetupSource.Log.WindowOpened();

        if (Content is FrameworkElement root)
        {
            _lastTheme = root.ActualTheme;
            root.ActualThemeChanged += OnRootActualThemeChanged;
        }
    }

    private ElementTheme _lastTheme;

    private void OnRootActualThemeChanged(FrameworkElement sender, object args)
    {
        var to = sender.ActualTheme;
        if (to == _lastTheme) return;
        string source = ThemeRequestSourceProbe.Consume() ?? "system";
        DeckleThemeSource.Log.ThemeChanged(
            "setup", _lastTheme.ToString(), to.ToString(), source);
        _lastTheme = to;
    }

    public void SetStepHeader(string title, string subtitle)
    {
        StepTitle.Text    = title;
        StepSubtitle.Text = subtitle;
    }

    public void SetBackEnabled(bool enabled)
    {
        BackButton.IsEnabled = enabled;
        ApplyStepStates();
    }

    public void SetTotalEstimate(string? message)
    {
        TotalEstimateBar.Message = message ?? "";
        TotalEstimateBar.IsOpen  = message is not null;
    }

    public void SetNextEnabled(bool enabled)  => NextButton.IsEnabled = enabled;
    public void SetNextLabel(string label)    => NextButton.Content   = label;
    public void SetNextVisible(bool visible)  => NextButton.Visibility   = ToVisibility(visible);
    public void SetCancelVisible(bool visible) => CancelButton.Visibility = ToVisibility(visible);

    public void Complete(bool success)
    {
        DeckleSetupSource.Log.WindowClosing();
        DeckleSetupSource.Log.WindowClosingDetail(success);
        if (!_completion.Task.IsCompleted) _completion.TrySetResult(success);
        Close();
    }

    private SetupStep _currentStep = SetupStep.Modules;
    private readonly List<(SetupStep Step, NavigationViewItem Item)> _rail = new();

    private bool _railSyncing;

    private bool IsWizard => !Context.UpdateMode && !Context.RelocateMode;

    public void SetCurrentStep(SetupStep step)
    {
        _currentStep = step;
        RefreshStepRail();
    }

    private void RefreshStepRail()
    {
        if (!IsWizard) return;

        var visible = VisibleSteps();
        if (!visible.SequenceEqual(_rail.Select(r => r.Step)))
        {
            _railSyncing = true;
            try
            {
                Nav.MenuItems.Clear();
                _rail.Clear();
                foreach (SetupStep step in visible)
                {
                    var item = new NavigationViewItem
                    {
                        Content = Loc.Get($"Setup_Step_{step}_Label"),
                        Tag     = step,
                    };
                    _rail.Add((step, item));
                    Nav.MenuItems.Add(item);
                }
            }
            finally
            {
                _railSyncing = false;
            }
        }

        ApplyStepStates();
        NavigationPane.FitToLabels(Nav);
    }

    private List<SetupStep> VisibleSteps()
    {
        var steps = new List<SetupStep> { SetupStep.Modules };
        if (Context.InstallMode || Context.ResumesInstall) steps.Add(SetupStep.Location);
        steps.Add(SetupStep.Install);
        steps.Add(SetupStep.Finish);
        return steps;
    }

    private void ApplyStepStates()
    {
        if (_rail.Count == 0) return;

        bool canGoBack = BackButton.IsEnabled;
        _railSyncing = true;
        try
        {
            foreach (var (step, item) in _rail)
            {
                bool done = step < _currentStep;
                item.Icon      = new FontIcon { Glyph = done ? Glyphs.Badge.Success : StepGlyph(step) };
                item.IsEnabled = done ? canGoBack : step == _currentStep;
                if (step == _currentStep) Nav.SelectedItem = item;
            }
        }
        finally
        {
            _railSyncing = false;
        }
    }

    private static string StepGlyph(SetupStep step) => step switch
    {
        SetupStep.Modules       => Glyphs.Setup,
        SetupStep.Location      => Glyphs.Folder,
        SetupStep.Install       => Glyphs.Download,
        _                       => Glyphs.Launch,
    };

    private static Type? PageOf(SetupStep step) => step switch
    {
        SetupStep.Modules       => typeof(ModulesPage),
        SetupStep.Location      => typeof(FoldersPage),
        _                       => null,
    };

    private void OnStepSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_railSyncing) return;

        if (args.SelectedItem is NavigationViewItem { Tag: SetupStep target }
            && target < _currentStep
            && BackButton.IsEnabled
            && TryGoBackTo(target))
        {
            return;
        }

        ApplyStepStates();
    }

    private bool TryGoBackTo(SetupStep target)
    {
        Type? pageType = PageOf(target);
        if (pageType is null) return false;

        IList<PageStackEntry> stack = Body.BackStack;
        int index = -1;
        for (int i = stack.Count - 1; i >= 0; i--)
        {
            if (stack[i].SourcePageType == pageType) { index = i; break; }
        }
        if (index < 0) return false;

        while (stack.Count - 1 > index) stack.RemoveAt(stack.Count - 1);
        Body.GoBack();
        return true;
    }

    private static Visibility ToVisibility(bool visible) =>
        visible ? Visibility.Visible : Visibility.Collapsed;

    private const double WizardWidth = 960, WizardHeight = 880;
    private const double CardWidth   = 560, CardHeight   = 720;

    private const double SideMargins    = 2 * 40;
    private const double MinColumnWidth = 360;
    private const double MinHeight      = 400;

    private void ConfigureWindow()
    {
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        if (AppWindow is { } appWindow)
        {
            appWindow.Title = Loc.Get("Setup_WindowTitle");

            IntPtr hwnd  = WindowNative.GetWindowHandle(this);
            double scale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(hwnd));

            if (appWindow.Presenter is OverlappedPresenter presenter)
            {
                double minWidth = (IsWizard ? Nav.OpenPaneLength : 0) + SideMargins + MinColumnWidth;
                presenter.PreferredMinimumWidth  = (int)Math.Round(minWidth  * scale);
                presenter.PreferredMinimumHeight = (int)Math.Round(MinHeight * scale);
            }

            var area = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary);
            if (area is not null)
            {
                (double dipWidth, double dipHeight) = IsWizard ? (WizardWidth, WizardHeight) : (CardWidth, CardHeight);
                int w = Math.Min((int)Math.Round(dipWidth  * scale), (int)(area.WorkArea.Width  * 0.9));
                int h = Math.Min((int)Math.Round(dipHeight * scale), (int)(area.WorkArea.Height * 0.9));
                int x = area.WorkArea.X + (area.WorkArea.Width  - w) / 2;
                int y = area.WorkArea.Y + (area.WorkArea.Height - h) / 2;
                appWindow.MoveAndResize(new RectInt32(x, y, w, h));

                WindowingProbe.EmitWindowPositioned(hwnd, "setup", "Center");
            }

            if (appWindow.TitleBar is { } titleBar)
            {
                titleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
            }

            CaptionInsetCorrection.Attach(AppTitleBar, appWindow);
        }
    }

    private void OnPageNavigating(object sender, NavigatingCancelEventArgs e) =>
        TotalEstimateBar.IsOpen = false;

    private void OnPageNavigated(object sender, NavigationEventArgs e) =>
        PageScroller.ChangeView(null, 0, null, disableAnimation: true);

    private void OnBackClick(object sender, RoutedEventArgs e)   => BackRequested?.Invoke();
    private void OnNextClick(object sender, RoutedEventArgs e)   => NextRequested?.Invoke();
    private void OnCancelClick(object sender, RoutedEventArgs e) => Complete(false);

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (!_completion.Task.IsCompleted) _completion.TrySetResult(false);
    }
}
