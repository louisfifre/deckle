using System.Globalization;
using Deckle.Diagnostics;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;

namespace Deckle.Folders;

// WIC reads raw files only through a codec (Store Raw Image Extension); without it a NEF yields nothing
public static class CaptureDataReader
{
    private const int TagMake = 0x010F;
    private const int TagModel = 0x0110;
    private const int TagExposureTime = 0x829A;
    private const int TagFNumber = 0x829D;
    private const int TagIso = 0x8827;
    private const int TagDateTimeOriginal = 0x9003;
    private const int TagDateTimeDigitized = 0x9004;
    private const int TagOffsetTimeOriginal = 0x9011;
    private const int TagFocalLength = 0x920A;
    private const int TagLensMake = 0xA433;
    private const int TagLensModel = 0xA434;

    public static CaptureReading Read(string path)
    {
        IReadOnlyList<MetadataExtractor.Directory> directories;
        try
        {
            directories = ImageMetadataReader.ReadMetadata(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Fail(path, CaptureReadFailure.NotFound, ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(path, CaptureReadFailure.AccessDenied, ex);
        }
        catch (ImageProcessingException ex)
        {
            return Fail(path, CaptureReadFailure.UnknownFormat, ex);
        }
        catch (IOException ex)
        {
            return Fail(path, CaptureReadFailure.Unreadable, ex);
        }

        return new CaptureReading(FromDirectories(directories), CaptureReadFailure.None);
    }

    internal static CaptureData FromDirectories(IReadOnlyList<MetadataExtractor.Directory> directories)
    {
        ExifDirectoryBase[] exif = [.. directories.OfType<ExifDirectoryBase>()];

        DateTime? taken = Date(exif, TagDateTimeOriginal) ?? Date(exif, TagDateTimeDigitized);
        string? lensModel = Text(exif, TagLensModel);
        string? lensMake = Text(exif, TagLensMake);

        return new CaptureData
        {
            Taken = taken,
            TakenOffset = taken is null ? null : Offset(Text(exif, TagOffsetTimeOriginal)),
            CameraMake = Text(exif, TagMake),
            CameraModel = Text(exif, TagModel),
            Lens = lensModel is not null && lensMake is not null && !lensModel.StartsWith(lensMake, StringComparison.OrdinalIgnoreCase)
                ? $"{lensMake} {lensModel}"
                : lensModel,
            Exposure = Fraction(exif, TagExposureTime) is { } t && t.Numerator > 0 ? new ExposureTime(t.Numerator, t.Denominator) : null,
            FNumber = Positive(exif, TagFNumber),
            Iso = Integer(exif, TagIso),
            FocalLengthMm = Positive(exif, TagFocalLength),
            Place = Place(directories),
        };
    }

    private static string? Text(ExifDirectoryBase[] exif, int tag)
    {
        foreach (ExifDirectoryBase d in exif)
        {
            string? value = d.GetString(tag)?.Trim().TrimEnd('\0').Trim();
            if (!string.IsNullOrEmpty(value)) return value;
        }
        return null;
    }

    private static DateTime? Date(ExifDirectoryBase[] exif, int tag)
    {
        foreach (ExifDirectoryBase d in exif)
        {
            string? raw = d.GetString(tag)?.Trim();
            if (raw is not null && DateTime.TryParseExact(raw, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime value))
                return value;
        }
        return null;
    }

    private static Rational? Fraction(ExifDirectoryBase[] exif, int tag)
    {
        foreach (ExifDirectoryBase d in exif)
        {
            if (d.TryGetRational(tag, out Rational value) && value.Denominator != 0) return value;
        }
        return null;
    }

    private static double? Positive(ExifDirectoryBase[] exif, int tag) =>
        Fraction(exif, tag) is { } r && r.ToDouble() > 0 ? r.ToDouble() : null;

    private static int? Integer(ExifDirectoryBase[] exif, int tag)
    {
        foreach (ExifDirectoryBase d in exif)
        {
            if (d.TryGetInt32(tag, out int value) && value > 0) return value;
        }
        return null;
    }

    private static TimeSpan? Offset(string? raw)
    {
        if (raw is null || raw.Length != 6 || (raw[0] != '+' && raw[0] != '-')) return null;
        if (!TimeSpan.TryParseExact(raw[1..], @"hh\:mm", CultureInfo.InvariantCulture, out TimeSpan span)) return null;
        return raw[0] == '-' ? span.Negate() : span;
    }

    private static GeoPoint? Place(IReadOnlyList<MetadataExtractor.Directory> directories)
    {
        foreach (GpsDirectory gps in directories.OfType<GpsDirectory>())
        {
            if (gps.TryGetGeoLocation(out GeoLocation location) && !(location.Latitude == 0 && location.Longitude == 0))
                return new GeoPoint(location.Latitude, location.Longitude);
        }
        return null;
    }

    private static CaptureReading Fail(string path, CaptureReadFailure failure, Exception ex)
    {
        DeckleFoldersSource.Log.CaptureDataReadFailed(Path.GetExtension(path).ToLowerInvariant(), failure.ToString(), ExceptionTypeName.Of(ex));
        return CaptureReading.Failed(failure);
    }
}
