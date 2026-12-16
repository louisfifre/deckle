using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Deckle.Catalog;
using Deckle.Lighting;
using Deckle.Shell;
using Deckle.Vision;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Deckle.Localization;

namespace Deckle.Lighting.Ambient.Views;

public sealed partial class AmbientPreviewCard : UserControl
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(200);

    private const double ZoneFillOpacity = 0.4;

    private const double RateWindowSeconds = 1.0;

    private const double NarrowReadoutsWidth = 240;

    private readonly DispatcherTimer _timer = new() { Interval = RefreshInterval };
    private readonly Dictionary<string, (Rectangle Swatch, SolidColorBrush Fill)> _swatches = new();
    private readonly Dictionary<LightZone, SolidColorBrush> _zoneBrushes = new();

    private AmbientEngine? _engine;
    private bool _isActive;
    private bool _scanRequestInFlight;

    private bool _scanHeld;

    private string? _scanMonitor;

    private SolidColorBrush[]? _cellBrushes;
    private int _cols;
    private int _rows;
    private Windows.Graphics.SizeInt32? _builtSize;
    private double _stageWidth;
    private double _stageHeight;
    private bool _cellsShowCapture;
    private long _rateFrames;
    private long _rateTimestamp;

    private long _seenFrames;
    private long _seenFramesAt;

    public event RoutedEventHandler? CloseRequested;

    public AmbientPreviewCard()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => Refresh();
        Loaded   += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += OnSizeChanged;
    }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value) return;
            _isActive = value;
            _scanHeld = false;
            UpdateState();
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        => VisualStateManager.GoToState(
            this,
            e.NewSize.Width < NarrowReadoutsWidth ? "NarrowReadouts" : "WideReadouts",
            useTransitions: false);

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _engine = AmbientEngine.Current;
        if (_engine is not null) _engine.StateChanged += OnEngineStateChanged;
        AmbientSettingsService.Instance.Changed += OnSettingsChanged;
        UpdateState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_engine is not null)
        {
            _engine.StateChanged -= OnEngineStateChanged;
            _ = _engine.StopPreviewScanAsync();
        }
        AmbientSettingsService.Instance.Changed -= OnSettingsChanged;
        _engine = null;
        _timer.Stop();
        PauseToggle.IsChecked = false;
    }

    private void OnEngineStateChanged(AmbientEngineState state)
        => DispatcherQueue.TryEnqueueObserved(
            operation: "ui-update", caller: "ambient-preview-card",
            callback: () =>
            {
                _scanHeld = false;
                UpdateState();
            },
            rejectSource: "AMBIENT", rejectWhat: "preview state");

    private void OnSettingsChanged()
        => DispatcherQueue.TryEnqueueObserved(
            operation: "settings-reload", caller: "ambient-preview-card",
            callback: OnSettingsChangedOnUi,
            rejectSource: "AMBIENT", rejectWhat: "preview settings");

    private void OnSettingsChangedOnUi()
    {
        var settings = AmbientSettingsService.Instance.Current;
        if (_engine is { IsPreviewScanning: true } engine
            && !string.Equals(settings.SelectedMonitorDeviceName, _scanMonitor, StringComparison.Ordinal))
        {
            _ = RestartScanAsync(engine);
            return;
        }

        UpdateState();
    }

    private void ZonesToggle_Click(object sender, RoutedEventArgs e) => UpdateZoneOverlay(Emitted());

    private void PauseToggle_Click(object sender, RoutedEventArgs e) => UpdateState();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, e);

    private void RetryButton_Click(object sender, RoutedEventArgs e)
    {
        var engine = _engine;
        if (engine is null) return;

        if (engine.IsPreviewScanning)
        {
            _ = RestartScanAsync(engine);
            return;
        }

        _scanHeld = false;
        UpdateState();
    }

    private static bool RunCaptures(AmbientEngine engine)
        => engine.State is AmbientEngineState.Starting or AmbientEngineState.Running;

    private bool HasCapture(AmbientEngine? engine)
        => engine is not null && (RunCaptures(engine) || engine.IsPreviewScanning);

    private void UpdateState()
    {
        var engine = _engine;
        bool shown = _isActive && IsLoaded;

        if (engine is not null)
        {
            if (shown && !_scanHeld && engine.State == AmbientEngineState.Off && !engine.IsPreviewScanning)
                _ = RequestScanAsync(engine);
            else if (!shown && engine.IsPreviewScanning)
                _ = engine.StopPreviewScanAsync();
        }

        bool capturing = HasCapture(engine);
        PauseToggle.IsEnabled = capturing;
        if (!capturing) PauseToggle.IsChecked = false;
        if (capturing) Block.IsLive = true;

        bool paused = PauseToggle.IsChecked == true;
        if (shown && capturing && !paused)
        {
            if (!_timer.IsEnabled)
            {
                _rateTimestamp = 0;
                _timer.Start();
                Refresh();
            }
        }
        else
        {
            _timer.Stop();
            if (!capturing) ShowDisplayFrame();
        }

        UpdateProblem(engine, shown, capturing);
    }

    private void UpdateProblem(AmbientEngine? engine, bool shown, bool capturing)
    {
        long now = Stopwatch.GetTimestamp();
        long frames = engine?.CapturedFrames ?? 0;
        if (!capturing || frames != _seenFrames || _seenFramesAt == 0)
        {
            _seenFrames = frames;
            _seenFramesAt = now;
        }

        bool paused = PauseToggle.IsChecked == true;
        bool scanFailed = _scanHeld && engine is { State: AmbientEngineState.Off, IsPreviewScanning: false };
        var problem = shown && !paused
            ? AmbientPreviewHealth.Classify(
                scanFailed, capturing,
                TimeSpan.FromSeconds((now - _seenFramesAt) / (double)Stopwatch.Frequency))
            : AmbientPreviewProblem.None;

        switch (problem)
        {
            case AmbientPreviewProblem.ScanFailed:
                ProblemBar.Title = Loc.Get("AmbientPreview_ScanFailed_Title");
                ProblemBar.Message = Loc.Get("AmbientPreview_ScanFailed_Message");
                break;
            case AmbientPreviewProblem.NoFrames:
                ProblemBar.Title = Loc.Get("AmbientPreview_NoFrames_Title");
                ProblemBar.Message = Loc.Get("AmbientPreview_NoFrames_Message");
                break;
        }

        RetryButton.Visibility = engine is { IsRunning: true } ? Visibility.Collapsed : Visibility.Visible;
        ProblemBar.IsOpen = problem != AmbientPreviewProblem.None;
    }

    private async Task RequestScanAsync(AmbientEngine engine)
    {
        if (_scanRequestInFlight) return;
        _scanRequestInFlight = true;
        try
        {
            var settings = AmbientSettingsService.Instance.Current;
            _scanMonitor = settings.SelectedMonitorDeviceName;
            if (!await engine.StartPreviewScanAsync()) _scanHeld = true;
        }
        finally
        {
            _scanRequestInFlight = false;
        }

        if (!ReferenceEquals(engine, _engine) || !_isActive || !IsLoaded)
        {
            _ = engine.StopPreviewScanAsync();
            return;
        }
        UpdateState();
    }

    private async Task RestartScanAsync(AmbientEngine engine)
    {
        await engine.StopPreviewScanAsync(AmbientPreviewScanEndReasons.SettingsChanged);
        _scanHeld = false;
        if (ReferenceEquals(engine, _engine)) UpdateState();
    }

    private void Refresh()
    {
        var engine = _engine;
        if (!HasCapture(engine))
        {
            if (engine is { State: AmbientEngineState.Off }) _scanHeld = true;
            UpdateState();
            return;
        }

        UpdateProblem(engine, shown: true, capturing: true);

        var sample = engine!.LatestSample;
        var size = engine.SourceSize;
        if (sample is null)
        {
            if (_cellBrushes is null) DrawDisplayFrame();
            UpdateZoneOverlay(Emitted());
            return;
        }

        if (_cellBrushes is null || sample.Cols != _cols || sample.Rows != _rows || size != _builtSize)
            BuildGrid(sample.Cols, sample.Rows, size);

        int total = Math.Min(sample.Grid.Length, _cellBrushes!.Length);
        for (int i = 0; i < total; i++)
            _cellBrushes[i].Color = sample.Grid[i];
        _cellsShowCapture = true;

        var emitted = Emitted();
        UpdateSwatches(engine, emitted);
        UpdateZoneOverlay(emitted);
        UpdateReadouts(engine, size);
    }

    private IReadOnlyDictionary<string, LightColor> Emitted()
        => _engine is { IsRunning: true } engine
            ? engine.SnapshotEmittedColors()
            : new Dictionary<string, LightColor>();

    private void ShowDisplayFrame()
    {
        var display = DrawDisplayFrame();
        if (display is null)
        {
            Block.IsLive = false;
            ClearReadouts();
            return;
        }

        if (_cellsShowCapture) ClearCells();

        Block.IsLive = true;
        EmittedSwatches.Children.Clear();
        _swatches.Clear();
        UpdateZoneOverlay(Emitted());

        CaptureReadout.Value = Loc.Format("AmbientPreview_Display_Format", display.Width, display.Height);
        GridReadout.Value = Loc.Format("AmbientPreview_Grid_Format", _cols, _rows);
        RateReadout.Value = null;
        OutputReadout.Value = Loc.Get("AmbientPreview_Output_Off");
    }

    private CaptureMonitor? DrawDisplayFrame()
    {
        var settings = AmbientSettingsService.Instance.Current;
        var display = AmbientCaptureTarget.Resolve(
            ScreenCaptureService.GetAvailableMonitors(), settings.SelectedMonitorDeviceName);
        if (display is null) return null;

        var size = new Windows.Graphics.SizeInt32 { Width = display.Width, Height = display.Height };
        var (cols, rows) = FrameSampler.GridFor(display.Width, display.Height);
        if (_cellBrushes is null || cols != _cols || rows != _rows || size != _builtSize)
            BuildGrid(cols, rows, size);
        return display;
    }

    private void ClearCells()
    {
        if (_cellBrushes is not null)
        {
            foreach (var brush in _cellBrushes)
                brush.Color = Microsoft.UI.Colors.Transparent;
        }
        _cellsShowCapture = false;
    }

    private void ClearReadouts()
    {
        EmittedSwatches.Children.Clear();
        _swatches.Clear();
        CaptureReadout.Value = null;
        GridReadout.Value = null;
        RateReadout.Value = null;
        OutputReadout.Value = null;
    }

    private void BuildGrid(int cols, int rows, Windows.Graphics.SizeInt32? size)
    {
        CellsGrid.RowDefinitions.Clear();
        CellsGrid.ColumnDefinitions.Clear();
        CellsGrid.Children.Clear();

        double cellWidth  = size is { Width: > 0 } s1 ? (double)s1.Width / cols : 1;
        double cellHeight = size is { Height: > 0 } s2 ? (double)s2.Height / rows : 1;

        for (int c = 0; c < cols; c++)
            CellsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cellWidth) });
        for (int r = 0; r < rows; r++)
            CellsGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(cellHeight) });

        _cellBrushes = new SolidColorBrush[cols * rows];
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                var brush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                var cell = new Rectangle { Fill = brush };
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                CellsGrid.Children.Add(cell);
                _cellBrushes[r * cols + c] = brush;
            }
        }

        _cols = cols;
        _rows = rows;
        _builtSize = size;
        _cellsShowCapture = false;
        _stageWidth  = cellWidth * cols;
        _stageHeight = cellHeight * rows;
        ZoneOverlay.Width  = _stageWidth;
        ZoneOverlay.Height = _stageHeight;
    }

    private void UpdateReadouts(AmbientEngine engine, Windows.Graphics.SizeInt32? size)
    {
        if (size is { Width: > 0, Height: > 0 } s)
        {
            CaptureReadout.Value = Loc.Format("AmbientPreview_Capture_Format",
                s.Width, s.Height,
                Loc.Get(engine.IsHdr ? "AmbientPreview_Hdr" : "AmbientPreview_Sdr"));
        }

        GridReadout.Value = Loc.Format("AmbientPreview_Grid_Format", _cols, _rows);

        OutputReadout.Value = engine.IsPreviewScanning
            ? Loc.Get("AmbientPreview_Output_Off")
            : engine.HasOutput ? Loc.Get("AmbientPreview_Output_Stream") : null;

        UpdateRate(engine);
    }

    private void UpdateRate(AmbientEngine engine)
    {
        long frames = engine.CapturedFrames;
        long now = Stopwatch.GetTimestamp();

        if (_rateTimestamp == 0 || frames < _rateFrames)
        {
            _rateFrames = frames;
            _rateTimestamp = now;
            return;
        }

        double elapsed = (now - _rateTimestamp) / (double)Stopwatch.Frequency;
        if (elapsed < RateWindowSeconds) return;

        double fps = (frames - _rateFrames) / elapsed;
        RateReadout.Value = Loc.Format("AmbientPreview_Rate_Format", Math.Round(fps));
        _rateFrames = frames;
        _rateTimestamp = now;
    }

    private void UpdateSwatches(AmbientEngine engine, IReadOnlyDictionary<string, LightColor> emitted)
    {
        bool sameSet = emitted.Count == _swatches.Count;
        if (sameSet)
        {
            foreach (var key in emitted.Keys)
                if (!_swatches.ContainsKey(key)) { sameSet = false; break; }
        }

        if (!sameSet)
        {
            EmittedSwatches.Children.Clear();
            _swatches.Clear();
            foreach (var (id, color) in emitted)
            {
                var fill = new SolidColorBrush(ToColor(color));
                var swatch = new Rectangle
                {
                    Width  = 20,
                    Height = 20,
                    RadiusX = 4,
                    RadiusY = 4,
                    Fill   = fill,
                    Stroke = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                    StrokeThickness = 1,
                };
                ToolTipService.SetToolTip(swatch, DisplayNameOf(engine, id));
                _swatches[id] = (swatch, fill);
                EmittedSwatches.Children.Add(swatch);
            }
            return;
        }

        foreach (var (id, color) in emitted)
            _swatches[id].Fill.Color = ToColor(color);
    }

    private void UpdateZoneOverlay(IReadOnlyDictionary<string, LightColor> emitted)
    {
        var engine = _engine;
        var settings = AmbientSettingsService.Instance.Current;
        bool running = engine is { IsRunning: true };

        bool show = ZonesToggle.IsChecked == true;

        IReadOnlyDictionary<string, LightZone> assignments = running
            ? engine!.EffectiveZones()
            : settings.LightZones;
        var used = AmbientPreviewZones.Used(assignments);

        LayoutZoneRects(settings);
        ApplyZone(LightZone.Top,    ZoneTopRect,    show && used.Contains(LightZone.Top),    running, assignments, emitted);
        ApplyZone(LightZone.Bottom, ZoneBottomRect, show && used.Contains(LightZone.Bottom), running, assignments, emitted);
        ApplyZone(LightZone.Left,   ZoneLeftRect,   show && used.Contains(LightZone.Left),   running, assignments, emitted);
        ApplyZone(LightZone.Right,  ZoneRightRect,  show && used.Contains(LightZone.Right),  running, assignments, emitted);
    }

    private void ApplyZone(
        LightZone zone,
        Rectangle rect,
        bool show,
        bool running,
        IReadOnlyDictionary<string, LightZone> assignments,
        IReadOnlyDictionary<string, LightColor> emitted)
    {
        if (!show)
        {
            rect.Visibility = Visibility.Collapsed;
            return;
        }

        if (!running)
        {
            rect.Fill = (Brush)Application.Current.Resources["ControlStrongFillColorDefaultBrush"];
            rect.Visibility = Visibility.Visible;
            return;
        }

        LightColor? color = null;
        foreach (var (id, assigned) in assignments)
        {
            if (assigned == zone && emitted.TryGetValue(id, out var c)) { color = c; break; }
        }

        if (color is null)
        {
            rect.Visibility = Visibility.Collapsed;
            return;
        }

        if (!_zoneBrushes.TryGetValue(zone, out var brush))
        {
            brush = new SolidColorBrush { Opacity = ZoneFillOpacity };
            _zoneBrushes[zone] = brush;
        }
        brush.Color = ToColor(color.Value);
        rect.Fill = brush;
        rect.Visibility = Visibility.Visible;
    }

    private void LayoutZoneRects(AmbientSettings settings)
    {
        double w = _stageWidth;
        double h = _stageHeight;
        if (w <= 0 || h <= 0 || _cols <= 0 || _rows <= 0) return;

        var (topBottom, leftRight) = AmbientZoneSampler.ResolveBandShares(
            settings.BorderMode, settings.BorderDepth, settings.BorderCells, _cols, _rows);
        double bandH = h * topBottom;
        double bandV = w * leftRight;

        Place(ZoneTopRect,    0,          0,          w,     bandH);
        Place(ZoneBottomRect, 0,          h - bandH,  w,     bandH);
        Place(ZoneLeftRect,   0,          0,          bandV, h);
        Place(ZoneRightRect,  w - bandV,  0,          bandV, h);
    }

    private static void Place(Rectangle rect, double left, double top, double width, double height)
    {
        Canvas.SetLeft(rect, left);
        Canvas.SetTop(rect, top);
        rect.Width  = width;
        rect.Height = height;
    }

    private static string DisplayNameOf(AmbientEngine engine, string key)
    {
        if (engine.MultiLights is { } lights)
        {
            foreach (var light in lights)
                if (light.Id == key)
                    return string.IsNullOrWhiteSpace(light.Name) ? key : light.Name;
        }
        return key;
    }

    private static Windows.UI.Color ToColor(LightColor color)
        => Windows.UI.Color.FromArgb(0xFF, color.R, color.G, color.B);
}
