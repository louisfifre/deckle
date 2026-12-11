using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.Localization;
using Deckle.Shell;
using Deckle.Shell.WindowChrome;
using Deckle.Transcription;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WinRT.Interop;

namespace Deckle.App;

public sealed partial class TranscribeRewriteWindow : Window
{
    private readonly IntPtr _hwnd;
    private readonly TranscribeRewriteHistory _history = new();

    public Func<string, Action<TranscribedUtterance>, Task<string?>>? TranscribeFile { get; set; }

    public Func<string, RewriteProfile, GenerationResult>? Rewrite { get; set; }

    public Action? OnShowRewriteSettingsRequested { get; set; }

    public TranscribeRewriteWindow()
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);

        string? icon = IconAssets.ResolveImagePath(recording: false);
        if (icon is not null)
            AppTitleBarIcon.ImageSource = new BitmapImage(new Uri(icon));
        IconAssets.ApplyToWindow(AppWindow);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        CaptionInsetCorrection.Attach(AppTitleBar, AppWindow);
        SystemBackdrop = new MicaBackdrop();
        Title = Loc.Get("TranscribeRewrite_WindowTitle");

        double dpiScale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Min((int)(640 * dpiScale), workArea.Width),
            Math.Min((int)(480 * dpiScale), workArea.Height)));

        var presenter = OverlappedPresenter.Create();
        presenter.PreferredMinimumWidth  = (int)(520 * dpiScale);
        presenter.PreferredMinimumHeight = (int)(320 * dpiScale);
        AppWindow.SetPresenter(presenter);

        AppWindow.Closing += (_, args) =>
        {
            SaveOpenFile();
            if (!_running && !_filesRunning) return;
            args.Cancel = true;
            AppWindow.Hide();
        };

        InitializeFiles();
        LabelIconButtons();
        LoadProfiles();
        LlmSettingsService.Instance.Changed += OnLlmSettingsChanged;
        OutlineHost.SizeChanged += (_, _) => RebuildOutlineForSize();
        Closed += (_, _) =>
        {
            LlmSettingsService.Instance.Changed -= OnLlmSettingsChanged;
            _autoSaveTimer?.Stop();
            DisposeOutline();
        };

        UpdateCommands();
    }

    public void ShowAndActivate()
    {
        if (AppWindow.Presenter is OverlappedPresenter op &&
            op.State == OverlappedPresenterState.Minimized)
        {
            op.Restore();
        }

        AppWindow.Show();
        Activate();
        NativeMethods.SetForegroundWindow(_hwnd);
        WindowingProbe.EmitWindowPositioned(_hwnd, "transcribe-rewrite", "Center");
    }

    private void LabelIconButtons()
    {
        Label(UndoButton, "TranscribeRewrite_Undo");
        Label(RedoButton, "TranscribeRewrite_Redo");
        Label(RewriteSettingsButton, "TranscribeRewrite_RewriteSettings");
        StopLabel.Text = Loc.Get("TranscribeRewrite_Stop");
        ToolTipService.SetToolTip(StopButton, Loc.Get("TranscribeRewrite_StopTip"));

        static void Label(Button button, string key)
        {
            string text = Loc.Get(key);
            ToolTipService.SetToolTip(button, text);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, text);
        }
    }

    private void LoadProfiles()
    {
        string? selectedId = (ProfileBox.SelectedItem as RewriteProfile)?.Id;
        List<RewriteProfile> profiles = LlmSettingsService.Instance.Current.Profiles.ToList();
        ProfileBox.ItemsSource = profiles;
        ProfileBox.SelectedItem =
            profiles.FirstOrDefault(p => p.Id == (selectedId ?? s_lastProfileId))
            ?? profiles.FirstOrDefault();
    }

    private static string? s_lastProfileId;

    private void OnLlmSettingsChanged()
        => DispatcherQueue.TryEnqueue(LoadProfiles);
}
