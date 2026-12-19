using System.Globalization;

namespace Deckle.Movies;

public enum SheetValueSource
{
    Written,
    FormatDefault,
    Derived,
}

public sealed record SheetRow(string Label, string Value, SheetValueSource Source);

public sealed record SheetSection(string Title, IReadOnlyList<SheetRow> Rows);

public sealed record FilmSheet(
    string Heading,
    string? Subheading,
    IReadOnlyList<SheetSection> Sections,
    FilmReadFailure? Failure)
{
    public static FilmSheet For(FilmEntry entry)
    {
        string heading = FilmSummary.DisplayName(entry);
        FilmDescription? description = entry.Reading.Description;

        string? subheading = description is not null && !string.IsNullOrWhiteSpace(description.Title) ? entry.FileName : null;

        var file = new List<SheetRow>
        {
            new(SheetLabels.FileName, entry.FileName, SheetValueSource.Written),
            new(SheetLabels.Folder, entry.FolderPath, SheetValueSource.Written),
        };

        if (description is null)
            return new FilmSheet(heading, subheading, [new SheetSection(SheetLabels.FileSection, file)], entry.Reading.Failure);

        file.Add(Written(SheetLabels.Title, description.Title));
        file.Add(new SheetRow(SheetLabels.Duration, FilmSummary.Duration(description.DurationSeconds) ?? SheetLabels.NoneWritten, SheetValueSource.Written));
        file.Add(Written(SheetLabels.MuxingApplication, description.MuxingApp));
        file.Add(Written(SheetLabels.WritingApplication, description.WritingApp));

        var sections = new List<SheetSection> { new(SheetLabels.FileSection, file) };
        sections.AddRange(description.Tracks.Select(TrackSection));
        return new FilmSheet(heading, subheading, sections, null);
    }

    private static SheetSection TrackSection(FilmTrack track)
    {
        string kind = track.Kind switch
        {
            FilmTrackKind.Video => SheetLabels.VideoKind,
            FilmTrackKind.Audio => SheetLabels.AudioKind,
            FilmTrackKind.Subtitle => SheetLabels.SubtitleKind,
            _ => SheetLabels.OtherKind,
        };
        string title = track.Kind == FilmTrackKind.Other
            ? string.Create(CultureInfo.InvariantCulture, $"Track {track.Number} · {kind} ({track.KindCode})")
            : string.Create(CultureInfo.InvariantCulture, $"Track {track.Number} · {kind}");

        var rows = new List<SheetRow>
        {
            new(SheetLabels.Format, track.CodecId, SheetValueSource.Written),
            Written(SheetLabels.Name, track.Name),
            new(SheetLabels.Language, track.Language, Source(track.WrittenLanguage)),
            new(SheetLabels.DefaultTrack, YesNo(track.IsDefault), Source(track.WrittenDefault)),
            new(SheetLabels.Forced, YesNo(track.IsForced), Source(track.WrittenForced)),
        };

        if (track.Video is { } video)
            rows.Add(new SheetRow(SheetLabels.ImageSize,
                string.Create(CultureInfo.InvariantCulture, $"{video.PixelWidth} × {video.PixelHeight}"), SheetValueSource.Written));

        if (track.Audio is { } audio)
        {
            rows.Add(new SheetRow(SheetLabels.Channels,
                audio.Channels.ToString(CultureInfo.InvariantCulture), Source(audio.WrittenChannels)));
            rows.Add(new SheetRow(SheetLabels.SamplingFrequency,
                Hertz(audio.SamplingFrequency), Source(audio.WrittenSamplingFrequency)));
            if (audio.OutputSamplingFrequency is { } output)
                rows.Add(new SheetRow(SheetLabels.OutputSamplingFrequency, Hertz(output), SheetValueSource.Written));
            if (audio.BitDepth is { } depth)
                rows.Add(new SheetRow(SheetLabels.BitDepth,
                    string.Create(CultureInfo.InvariantCulture, $"{depth} bit"), SheetValueSource.Written));
        }

        return new SheetSection(title, rows);
    }

    private static SheetRow Written(string label, string? value) =>
        new(label, string.IsNullOrWhiteSpace(value) ? SheetLabels.NoneWritten : value, SheetValueSource.Written);

    private static SheetValueSource Source<T>(T? written) where T : struct =>
        written is null ? SheetValueSource.FormatDefault : SheetValueSource.Written;

    private static SheetValueSource Source(string? written) =>
        written is null ? SheetValueSource.FormatDefault : SheetValueSource.Written;

    private static string YesNo(bool value) => value ? SheetLabels.Yes : SheetLabels.No;

    private static string Hertz(double frequency)
    {
        string number = double.IsFinite(frequency) && frequency == Math.Floor(frequency) && Math.Abs(frequency) < 1e15
            ? ((long)frequency).ToString(CultureInfo.InvariantCulture)
            : frequency.ToString("R", CultureInfo.InvariantCulture);
        return $"{number} Hz";
    }
}
