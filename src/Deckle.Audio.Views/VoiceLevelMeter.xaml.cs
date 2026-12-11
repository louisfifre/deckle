using System.ComponentModel;
using System.Diagnostics;
using Deckle.Catalog;
using Deckle.Shell;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Deckle.Localization;

namespace Deckle.Audio.Views;

public sealed partial class VoiceLevelMeter : UserControl
{
    private const double ReadoutInterval = 0.1;

    internal static readonly TimeSpan ListenTimeout = TimeSpan.FromMinutes(2);

    private const double CaptionGap = 4;

    private bool _painting;
    private double _readoutsAt = double.NegativeInfinity;
    private readonly DispatcherTimer _listenTimer = new() { Interval = ListenTimeout };
    private readonly MicrophoneLevelFeed _feed;

    private readonly Microsoft.UI.Dispatching.DispatcherQueue _dispatcher;

    private VoiceLevelMeterHost? _nextHost;
    private XamlRoot? _xamlRoot;

    private readonly object _levelLock = new();
    private VoiceDetector _detector = new(new CaptureSettings().VoiceLevelDbfs);
    private double? _barDbfs;
    private bool _voiced;
    private double _framePeakDbfs = double.NegativeInfinity;

    private readonly Queue<(double AtSeconds, double Dbfs)> _recent = new();
    private RecordingViewModel? _viewModel;
    private int _run;
    private double _exitDbfs;
    private double _entryDbfs;
    private double _peakDbfs = double.NegativeInfinity;
    private double _peakHeldSince;
    private double _canvasWidth;

    private readonly GestureHold _sliderHold = new();
    private bool _syncingSlider;

    public VoiceLevelMeter()
    {
        InitializeComponent();
        _dispatcher = DispatcherQueue;
        _feed = new MicrophoneLevelFeed(
            createCapture: () => new MicrophoneCapture(),
            host: () => _nextHost!,
            onLevel: OnLevel,
            onFailed: OnFeedFailed,
            onPulse: OnPulse,
            onSource: OnFeedSource);
        _listenTimer.Tick += (_, _) => OnListenTimedOut();
        Loaded += (_, _) => WatchHostVisibility();
        Unloaded += (_, _) =>
        {
            UnwatchHostVisibility();
            Stop();
        };

        ScaleMinText.Text = FormatDbfs(VoiceLevelMeterScale.MinDbfs);
        ScaleMaxText.Text = FormatDbfs(VoiceLevelMeterScale.MaxDbfs);
        ConfigureSlider();
        ApplyThumbInset();
        RebuildDetector();
    }

    private void ConfigureSlider()
    {
        _syncingSlider = true;
        try
        {
            LevelSlider.Minimum = VoiceLevelMeterScale.MinDbfs;
            LevelSlider.Maximum = VoiceLevelMeterScale.MaxDbfs;
            LevelSlider.StepFrequency = VoiceLevelMeterScale.SliderStepDb;
            LevelSlider.SmallChange = VoiceLevelMeterScale.SliderStepDb;
            LevelSlider.LargeChange = VoiceLevelMeterScale.SliderStepDb * 5;
        }
        finally { _syncingSlider = false; }

        LevelSlider.AddHandler(PointerPressedEvent,
            new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => _sliderHold.Begin()), handledEventsToo: true);
        var endGesture = new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) =>
        {
            if (_sliderHold.End() is double held) WriteVoiceLevel(held);
        });
        LevelSlider.AddHandler(PointerReleasedEvent, endGesture, handledEventsToo: true);
        LevelSlider.AddHandler(PointerCaptureLostEvent, endGesture, handledEventsToo: true);
        LevelSlider.AddHandler(PointerCanceledEvent, endGesture, handledEventsToo: true);
    }

    private void ApplyThumbInset()
    {
        double thumb = 18.0;
        try
        {
            if (Application.Current.Resources["SliderHorizontalThumbWidth"] is double width) thumb = width;
        }
        catch (Exception) { }
        var inset = new Thickness(thumb / 2, 0, thumb / 2, 0);
        ScaleRow.Margin = inset;
        MeterCanvas.Margin = inset;
        CaptionCanvas.Margin = inset;
    }

    private void LevelSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_syncingSlider) return;
        ShowLevel(e.NewValue);
        if (_sliderHold.Offer(e.NewValue)) WriteVoiceLevel(e.NewValue);
    }

    private void WriteVoiceLevel(double dbfs)
    {
        if (_viewModel is null || _viewModel.VoiceLevelDbfs == dbfs) return;
        _viewModel.VoiceLevelDbfs = dbfs;
    }

    private void SyncSlider(double dbfs)
    {
        _syncingSlider = true;
        try
        {
            if (LevelSlider.Value != dbfs) LevelSlider.Value = dbfs;
        }
        finally { _syncingSlider = false; }
    }

    public RecordingViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = value;
            if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            RebuildDetector();
        }
    }

    public void Stop()
    {
        _feed.Stop();
        Interlocked.Increment(ref _run);
        StopPainting();
        _listenTimer.Stop();
        ListenToggle.IsChecked = false;
        Block.IsLive = false;
        ClearLive();
    }

    private void ListenToggle_Click(object sender, RoutedEventArgs e)
    {
        if (ListenToggle.IsChecked == true) StartListening();
        else Stop();
    }

    private void StartListening()
    {
        FailureBar.IsOpen = false;
        ClearLive();

        var capture = CaptureSettingsService.Instance.Current;
        string device = _viewModel?.AudioInputEndpointId ?? capture.AudioInputEndpointId;
        _nextHost = new VoiceLevelMeterHost(device, capture.VoiceLevelDbfs);
        _feed.Start();

        ListenToggle.IsChecked = true;
        Block.IsLive = true;
        StartPainting();
        _listenTimer.Start();
    }

    private void StartPainting()
    {
        if (_painting) return;
        _painting = true;
        CompositionTarget.Rendering += OnRendering;
    }

    private void StopPainting()
    {
        if (!_painting) return;
        _painting = false;
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, object e) => Refresh();

    private void OnFeedSource(CaptureSource source)
    {
        int run = Volatile.Read(ref _run);
        _dispatcher.TryEnqueueObserved(
            operation: "ui-update", caller: "voice-level-meter",
            callback: () =>
            {
                if (run != _run) return;
                SignalReadout.Value = Loc.Get(source.Mode == CaptureMode.Raw
                    ? "RecordingVoiceMeter_Signal_Raw"
                    : "RecordingVoiceMeter_Signal_Default");
                SignalReadout.Status = source.Mode == CaptureMode.Raw ? ReadoutStatus.Neutral : ReadoutStatus.Caution;
            },
            rejectSource: "SETTINGS", rejectWhat: "voice meter source");
    }

    private void OnFeedFailed(MicrophoneLevelFeedFailure failure)
    {
        int run = Volatile.Read(ref _run);
        _dispatcher.TryEnqueueObserved(
            operation: "ui-update", caller: "voice-level-meter",
            callback: () => OnFailed(run, failure),
            rejectSource: "SETTINGS", rejectWhat: "voice meter failure");
    }

    private void OnFailed(int run, MicrophoneLevelFeedFailure failure)
    {
        if (run != _run) return;
        Stop();
        ShowNote(InfoBarSeverity.Warning, failure.Problem switch
        {
            MicrophoneProblem.NotDetected => "RecordingVoiceMeter_Failure_NotDetected",
            MicrophoneProblem.InUse       => "RecordingVoiceMeter_Failure_InUse",
            MicrophoneProblem.Ended       => "RecordingVoiceMeter_Failure_Ended",
            _                             => "RecordingVoiceMeter_Failure_Unavailable",
        });
    }

    private void OnListenTimedOut()
    {
        if (ListenToggle.IsChecked != true) return;
        Stop();
        ShowNote(InfoBarSeverity.Informational, "RecordingVoiceMeter_TimedOut");
    }

    private void ShowNote(InfoBarSeverity severity, string key)
    {
        FailureBar.Severity = severity;
        FailureBar.Title = Loc.Get(key);
        FailureBar.IsOpen = true;
    }

    private void WatchHostVisibility()
    {
        UnwatchHostVisibility();
        _xamlRoot = XamlRoot;
        if (_xamlRoot is not null) _xamlRoot.Changed += OnXamlRootChanged;
    }

    private void UnwatchHostVisibility()
    {
        if (_xamlRoot is not null) _xamlRoot.Changed -= OnXamlRootChanged;
        _xamlRoot = null;
    }

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (!sender.IsHostVisible && ListenToggle.IsChecked == true) Stop();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(RecordingViewModel.VoiceLevelDbfs):
                RebuildDetector();
                break;
            case nameof(RecordingViewModel.AudioInputEndpointId) when ListenToggle.IsChecked == true:
                Stop();
                StartListening();
                break;
        }
    }

    private void OnLevel(float rms)
    {
        double dbfs = VoiceLevelMeterScale.RmsToDbfs(rms);
        lock (_levelLock)
        {
            _voiced = _detector.Push(rms);
            if (dbfs > _framePeakDbfs) _framePeakDbfs = dbfs;
        }
    }

    private void OnPulse(CaptureLevel level)
    {
        double dbfs = VoiceLevelMeterScale.RmsToDbfs(level.Rms);
        lock (_levelLock)
        {
            _barDbfs = VoiceLevelMeterScale.Ballistic(_barDbfs, dbfs, level.DurationMs);
        }
    }

    private void RebuildDetector()
    {
        double level = _viewModel?.VoiceLevelDbfs ?? CaptureSettingsService.Instance.Current.VoiceLevelDbfs;
        if (double.IsNaN(level)) return;

        SyncSlider(level);
        ShowLevel(level);
    }

    private void ShowLevel(double level)
    {
        var detector = new VoiceDetector(level);
        lock (_levelLock)
        {
            _detector = detector;
            _voiced = false;
        }
        _exitDbfs = detector.ExitDbfs;
        _entryDbfs = detector.EntryDbfs;
        EntryCaption.Text = Loc.Format("RecordingVoiceMeter_EntryCaption_Format",
            (int)Math.Round(detector.EntryDbfs - detector.ExitDbfs));

        var entryVisibility = detector.EntryDbfs == detector.ExitDbfs
            ? Visibility.Collapsed
            : Visibility.Visible;
        EntryMark.Visibility = entryVisibility;
        EntryCaption.Visibility = entryVisibility;
        LayoutMarks();
    }

    private void MeterCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        _canvasWidth = e.NewSize.Width;
        LayoutMarks();
    }

    private void Caption_SizeChanged(object sender, SizeChangedEventArgs e) => LayoutCaptions();

    private void LayoutMarks()
    {
        double w = _canvasWidth;
        if (w <= 0) return;

        TrackRect.Width = w;

        double xExit = w * VoiceLevelMeterScale.Fraction(_exitDbfs);
        double xEntry = w * VoiceLevelMeterScale.Fraction(_entryDbfs);

        Canvas.SetLeft(VoiceBandRect, xExit);
        VoiceBandRect.Width = Math.Max(0, w - xExit);

        Canvas.SetLeft(VoiceMark, Math.Clamp(xExit - VoiceMark.Width / 2, 0, Math.Max(0, w - VoiceMark.Width)));

        double xLine = Math.Clamp(xEntry, 0.5, Math.Max(0.5, w - 0.5));
        EntryMark.X1 = xLine;
        EntryMark.X2 = xLine;

        LayoutCaptions();
    }

    private void LayoutCaptions()
    {
        double w = _canvasWidth;
        if (w <= 0) return;

        double xExit = w * VoiceLevelMeterScale.Fraction(_exitDbfs);
        double xEntry = w * VoiceLevelMeterScale.Fraction(_entryDbfs);

        double voiceWidth = VoiceCaption.ActualWidth;
        Canvas.SetLeft(VoiceCaption, Math.Clamp(xExit - CaptionGap - voiceWidth, 0, Math.Max(0, w - voiceWidth)));

        double entryWidth = EntryCaption.ActualWidth;
        Canvas.SetLeft(EntryCaption, Math.Clamp(xEntry + CaptionGap, 0, Math.Max(0, w - entryWidth)));
    }

    private void Refresh()
    {
        double? bar;
        bool voiced;
        double framePeak;
        lock (_levelLock)
        {
            bar = _barDbfs;
            voiced = _voiced;
            framePeak = _framePeakDbfs;
            _framePeakDbfs = double.NegativeInfinity;
        }

        if (bar is not { } level) return;

        double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        if (!double.IsNegativeInfinity(framePeak))
        {
            (_peakDbfs, _peakHeldSince) = VoiceLevelMeterScale.NextPeak(_peakDbfs, _peakHeldSince, framePeak, now);
            _recent.Enqueue((now, framePeak));
        }
        while (_recent.Count > 0 && now - _recent.Peek().AtSeconds > VoiceLevelMeterScale.LoudestWindowSeconds)
            _recent.Dequeue();

        PaintBar(level, voiced);

        if (now - _readoutsAt < ReadoutInterval) return;
        _readoutsAt = now;
        LevelReadout.Value = FormatDbfs(level);
        VoiceReadout.Value = Loc.Get(voiced ? "RecordingVoiceMeter_Voice" : "RecordingVoiceMeter_Silence");
        VoiceReadout.Status = voiced ? ReadoutStatus.Success : ReadoutStatus.Neutral;
        LoudestReadout.Value = _recent.Count > 0 ? FormatDbfs(_recent.Max(r => r.Dbfs)) : null;
    }

    private void PaintBar(double level, bool voiced)
    {
        double w = _canvasWidth;
        if (w <= 0) return;

        double fill = w * VoiceLevelMeterScale.Fraction(level);
        VoicedFillRect.Width = fill;
        SilentFillRect.Width = fill;
        VoicedFillRect.Visibility = voiced ? Visibility.Visible : Visibility.Collapsed;
        SilentFillRect.Visibility = voiced ? Visibility.Collapsed : Visibility.Visible;

        if (double.IsNegativeInfinity(_peakDbfs))
        {
            PeakRect.Visibility = Visibility.Collapsed;
            return;
        }
        double xPeak = w * VoiceLevelMeterScale.Fraction(_peakDbfs);
        Canvas.SetLeft(PeakRect, Math.Clamp(xPeak - PeakRect.Width / 2, 0, Math.Max(0, w - PeakRect.Width)));
        PeakRect.Visibility = Visibility.Visible;
    }

    private void ClearLive()
    {
        lock (_levelLock)
        {
            _barDbfs = null;
            _voiced = false;
            _framePeakDbfs = double.NegativeInfinity;
            _detector.Reset();
        }
        _peakDbfs = double.NegativeInfinity;
        _peakHeldSince = 0;
        _recent.Clear();
        _readoutsAt = double.NegativeInfinity;

        VoicedFillRect.Width = 0;
        SilentFillRect.Width = 0;
        VoicedFillRect.Visibility = Visibility.Collapsed;
        SilentFillRect.Visibility = Visibility.Visible;
        PeakRect.Visibility = Visibility.Collapsed;

        LevelReadout.Value = null;
        VoiceReadout.Value = null;
        VoiceReadout.Status = ReadoutStatus.None;
        LoudestReadout.Value = null;
        SignalReadout.Value = null;
        SignalReadout.Status = ReadoutStatus.None;
    }

    private static string FormatDbfs(double dbfs)
        => Loc.Format("RecordingVoiceMeter_Dbfs_Format", (int)Math.Round(dbfs));
}
