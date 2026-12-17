namespace Deckle.Lighting.Ambient;

public sealed class AmbientSettings
{
    public bool Enabled { get; set; } = false;

    public string? HueBridgeIp { get; set; }

    public string? HueBridgeId { get; set; }

    public string? HueUsername { get; set; }

    public string? HueLastGroupId { get; set; }

    public string? SelectedMonitorDeviceName { get; set; }

    public Dictionary<string, LightZone> LightZones { get; set; } = new();

    public Dictionary<string, double> LightBrightness { get; set; } = new();

    public BorderThicknessMode BorderMode { get; set; } = BorderThicknessMode.Share;

    public double BorderDepth { get; set; } = 0.33;

    public int BorderCells { get; set; } = 8;

    public double ExposureEv { get; set; } = 0.0;

    public double SaturationBoost { get; set; } = 1.0;

    public bool MinBrightnessEnabled { get; set; } = true;

    public int MinBrightness { get; set; } = 40;

    public double BrightnessCurveX1 { get; set; } = 0.33;

    public double BrightnessCurveY1 { get; set; } = 0.33;

    public double BrightnessCurveX2 { get; set; } = 0.67;

    public double BrightnessCurveY2 { get; set; } = 0.67;

    public int ChangeThreshold { get; set; } = 8;

    public double SmoothingAlpha { get; set; } = 0.15;

    public List<AmbientTuningProfile> TuningProfiles { get; set; } = new();
}

public enum BorderThicknessMode
{
    Share,

    Cells,
}
