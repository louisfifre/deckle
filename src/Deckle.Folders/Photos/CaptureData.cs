namespace Deckle.Folders;

public readonly record struct ExposureTime(long Numerator, long Denominator)
{
    public double Seconds => Denominator == 0 ? 0 : (double)Numerator / Denominator;
}

public readonly record struct GeoPoint(double Latitude, double Longitude);

public sealed record CaptureData
{
    public static readonly CaptureData Empty = new();

    public DateTime? Taken { get; init; }
    public TimeSpan? TakenOffset { get; init; }

    public string? CameraMake { get; init; }
    public string? CameraModel { get; init; }
    public string? Lens { get; init; }

    public ExposureTime? Exposure { get; init; }
    public double? FNumber { get; init; }
    public int? Iso { get; init; }
    public double? FocalLengthMm { get; init; }

    public GeoPoint? Place { get; init; }

    public bool IsEmpty => this == Empty;
}

public enum CaptureReadFailure
{
    None,
    NotFound,
    AccessDenied,
    UnknownFormat,
    Unreadable,
}

public sealed record CaptureReading(CaptureData Data, CaptureReadFailure Failure)
{
    public bool Succeeded => Failure == CaptureReadFailure.None;

    public static CaptureReading Failed(CaptureReadFailure failure) => new(CaptureData.Empty, failure);
}
