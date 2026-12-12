namespace Deckle.Movies;

// The words of a film's sheet that this logic library says: labels, section
// titles and the fixed values. This library has no catalog (the resw files
// live in the views library), so they stand here as English constants; they
// move to a catalog with the app's localisation.
public static class SheetLabels
{
    public const string FileSection = "File";

    public const string FileName = "File name";
    public const string Folder = "Folder";
    public const string Title = "Title";
    public const string Duration = "Duration";
    public const string MuxingApplication = "Muxing application";
    public const string WritingApplication = "Writing application";

    public const string Format = "Format";
    public const string Name = "Name";
    public const string Language = "Language";
    public const string DefaultTrack = "Default track";
    public const string Forced = "Forced";
    public const string ImageSize = "Image size";
    public const string Channels = "Channels";
    public const string SamplingFrequency = "Sampling frequency";
    public const string OutputSamplingFrequency = "Output sampling frequency";
    public const string BitDepth = "Bit depth";

    // What a row says when the file wrote nothing for a value that has no
    // default: a fact of the file, not a value the format filled in.
    public const string NoneWritten = "None written";
    public const string Yes = "Yes";
    public const string No = "No";

    public const string VideoKind = "Video";
    public const string AudioKind = "Audio";
    public const string SubtitleKind = "Subtitles";
    public const string OtherKind = "Other";
}
