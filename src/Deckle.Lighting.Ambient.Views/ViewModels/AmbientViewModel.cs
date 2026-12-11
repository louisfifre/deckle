using CommunityToolkit.Mvvm.ComponentModel;

namespace Deckle.Lighting.Ambient.Views;

public partial class AmbientViewModel : ObservableObject
{
    private bool _isSyncing;

    [ObservableProperty]
    public partial double ExposureEv { get; set; }

    [ObservableProperty]
    public partial double SaturationBoost { get; set; }

    [ObservableProperty]
    public partial double BrightnessCurveX1 { get; set; }

    [ObservableProperty]
    public partial double BrightnessCurveY1 { get; set; }

    [ObservableProperty]
    public partial double BrightnessCurveX2 { get; set; }

    [ObservableProperty]
    public partial double BrightnessCurveY2 { get; set; }

    [ObservableProperty]
    public partial double SmoothingAlpha { get; set; }

    [ObservableProperty]
    public partial int ChangeThreshold { get; set; }

    [ObservableProperty]
    public partial int MinBrightness { get; set; }

    [ObservableProperty]
    public partial bool MinBrightnessEnabled { get; set; }

    [ObservableProperty]
    public partial BorderThicknessMode BorderMode { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BorderDepthPercent))]
    public partial double BorderDepth { get; set; }

    public double BorderDepthPercent
    {
        get => BorderDepth * 100.0;
        set => BorderDepth = value / 100.0;
    }

    [ObservableProperty]
    public partial int BorderCells { get; set; }

    [ObservableProperty]
    public partial bool Enabled { get; set; }

    [ObservableProperty]
    public partial bool CanReset { get; set; }

    partial void OnExposureEvChanged(double value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("Exposure", $"{value:F2} EV");
        AmbientSettingsService.Instance.Current.ExposureEv = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnSaturationBoostChanged(double value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("Saturation", $"{value * 100.0:F0} %");
        AmbientSettingsService.Instance.Current.SaturationBoost = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnMinBrightnessChanged(int value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("MinBrightness", value.ToString());
        AmbientSettingsService.Instance.Current.MinBrightness = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnMinBrightnessEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("MinBrightnessEnabled", value ? "on" : "off");
        AmbientSettingsService.Instance.Current.MinBrightnessEnabled = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnBrightnessCurveX1Changed(double value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("BrightnessCurveX1", value.ToString("F2"));
        AmbientSettingsService.Instance.Current.BrightnessCurveX1 = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnBrightnessCurveY1Changed(double value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("BrightnessCurveY1", value.ToString("F2"));
        AmbientSettingsService.Instance.Current.BrightnessCurveY1 = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnBrightnessCurveX2Changed(double value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("BrightnessCurveX2", value.ToString("F2"));
        AmbientSettingsService.Instance.Current.BrightnessCurveX2 = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnBrightnessCurveY2Changed(double value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("BrightnessCurveY2", value.ToString("F2"));
        AmbientSettingsService.Instance.Current.BrightnessCurveY2 = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnSmoothingAlphaChanged(double value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("SmoothingAlpha", value.ToString("F2"));
        AmbientSettingsService.Instance.Current.SmoothingAlpha = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnChangeThresholdChanged(int value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("ChangeThreshold", value.ToString());
        AmbientSettingsService.Instance.Current.ChangeThreshold = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnBorderModeChanged(BorderThicknessMode value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("BorderMode", value.ToString());
        AmbientSettingsService.Instance.Current.BorderMode = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnBorderDepthChanged(double value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("BorderDepth", $"{value * 100.0:F0} %");
        AmbientSettingsService.Instance.Current.BorderDepth = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnBorderCellsChanged(int value)
    {
        if (_isSyncing) return;
        DeckleAmbientSource.Log.TuningChanged("BorderCells", value.ToString());
        AmbientSettingsService.Instance.Current.BorderCells = value;
        AmbientSettingsService.Instance.Save();
    }

    partial void OnEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        AmbientSettingsService.Instance.Current.Enabled = value;
        AmbientSettingsService.Instance.Save();
    }

    public AmbientViewModel()
    {
        _isSyncing = true;

        var d = new AmbientSettings();
        ExposureEv             = d.ExposureEv;
        SaturationBoost        = d.SaturationBoost;
        MinBrightness          = d.MinBrightness;
        MinBrightnessEnabled   = d.MinBrightnessEnabled;
        BrightnessCurveX1      = d.BrightnessCurveX1;
        BrightnessCurveY1      = d.BrightnessCurveY1;
        BrightnessCurveX2      = d.BrightnessCurveX2;
        BrightnessCurveY2      = d.BrightnessCurveY2;
        SmoothingAlpha         = d.SmoothingAlpha;
        ChangeThreshold        = d.ChangeThreshold;
        BorderMode             = d.BorderMode;
        BorderDepth            = d.BorderDepth;
        BorderCells            = d.BorderCells;
        Enabled                = d.Enabled;
    }

    public void Load()
    {
        _isSyncing = true;
        try
        {
            var service = AmbientSettingsService.Instance;
            var s = service.Current;
            ExposureEv            = s.ExposureEv;
            SaturationBoost       = s.SaturationBoost;
            MinBrightness         = s.MinBrightness;
            MinBrightnessEnabled  = s.MinBrightnessEnabled;
            BrightnessCurveX1     = s.BrightnessCurveX1;
            BrightnessCurveY1     = s.BrightnessCurveY1;
            BrightnessCurveX2     = s.BrightnessCurveX2;
            BrightnessCurveY2     = s.BrightnessCurveY2;
            SmoothingAlpha        = s.SmoothingAlpha;
            ChangeThreshold       = s.ChangeThreshold;
            BorderMode            = s.BorderMode;
            BorderDepth           = s.BorderDepth;
            BorderCells           = s.BorderCells;
            Enabled               = s.Enabled;
        }
        finally
        {
            _isSyncing = false;
        }
        RecomputeCanReset();
    }

    public void ResetDefaults()
    {
        var service = AmbientSettingsService.Instance;
        var d   = new AmbientSettings();
        var cur = service.Current;

        cur.ExposureEv           = d.ExposureEv;
        cur.SaturationBoost      = d.SaturationBoost;
        cur.BrightnessCurveX1    = d.BrightnessCurveX1;
        cur.BrightnessCurveY1    = d.BrightnessCurveY1;
        cur.BrightnessCurveX2    = d.BrightnessCurveX2;
        cur.BrightnessCurveY2    = d.BrightnessCurveY2;
        cur.SmoothingAlpha       = d.SmoothingAlpha;
        cur.ChangeThreshold      = d.ChangeThreshold;
        cur.MinBrightnessEnabled = d.MinBrightnessEnabled;
        cur.MinBrightness        = d.MinBrightness;
        ApplyZoneSamplingDefaults(cur, d);

        service.Save();
    }

    private static void ApplyZoneSamplingDefaults(AmbientSettings cur, AmbientSettings d)
    {
        cur.BorderMode  = d.BorderMode;
        cur.BorderDepth = d.BorderDepth;
        cur.BorderCells = d.BorderCells;
    }

    private void RecomputeCanReset()
    {
        var service = AmbientSettingsService.Instance;
        var d = new AmbientSettings();
        var s = service.Current;
        CanReset =
            s.ExposureEv            != d.ExposureEv ||
            s.SaturationBoost       != d.SaturationBoost ||
            s.BrightnessCurveX1     != d.BrightnessCurveX1 ||
            s.BrightnessCurveY1     != d.BrightnessCurveY1 ||
            s.BrightnessCurveX2     != d.BrightnessCurveX2 ||
            s.BrightnessCurveY2     != d.BrightnessCurveY2 ||
            s.SmoothingAlpha        != d.SmoothingAlpha ||
            s.ChangeThreshold       != d.ChangeThreshold ||
            s.MinBrightnessEnabled  != d.MinBrightnessEnabled ||
            s.MinBrightness         != d.MinBrightness ||
            s.BorderMode            != d.BorderMode ||
            s.BorderDepth           != d.BorderDepth ||
            s.BorderCells           != d.BorderCells;
    }
}
