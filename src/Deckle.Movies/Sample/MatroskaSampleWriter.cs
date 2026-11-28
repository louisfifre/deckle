using System.Buffers.Binary;
using System.Text;

namespace Deckle.Movies;

// Writes the head of a Matroska file in C#: the EBML header, a Segment of
// unknown size (as a streaming muxer writes it) holding Info and Tracks, then
// the start of one Cluster. No picture and no sound follow: the reader of the
// playback core stops at the tracks, and so do the samples.
//
// Each optional field is written only when given, so a sample can leave a value
// for the format to fill in (a track with no language reads "eng").
public static class MatroskaSampleWriter
{
    public const ulong VideoTrackType = 1;
    public const ulong AudioTrackType = 2;
    public const ulong SubtitleTrackType = 17;

    private static readonly byte[] EbmlHeader = [0x1A, 0x45, 0xDF, 0xA3];
    private static readonly byte[] DocType = [0x42, 0x82];
    private static readonly byte[] Segment = [0x18, 0x53, 0x80, 0x67];
    private static readonly byte[] Info = [0x15, 0x49, 0xA9, 0x66];
    private static readonly byte[] TimestampScale = [0x2A, 0xD7, 0xB1];
    private static readonly byte[] Duration = [0x44, 0x89];
    private static readonly byte[] Title = [0x7B, 0xA9];
    private static readonly byte[] MuxingApp = [0x4D, 0x80];
    private static readonly byte[] WritingApp = [0x57, 0x41];
    private static readonly byte[] Tracks = [0x16, 0x54, 0xAE, 0x6B];
    private static readonly byte[] TrackEntry = [0xAE];
    private static readonly byte[] TrackNumber = [0xD7];
    private static readonly byte[] TrackType = [0x83];
    private static readonly byte[] FlagDefault = [0x88];
    private static readonly byte[] FlagForced = [0x55, 0xAA];
    private static readonly byte[] Name = [0x53, 0x6E];
    private static readonly byte[] Language = [0x22, 0xB5, 0x9C];
    private static readonly byte[] CodecId = [0x86];
    private static readonly byte[] Video = [0xE0];
    private static readonly byte[] PixelWidth = [0xB0];
    private static readonly byte[] PixelHeight = [0xBA];
    private static readonly byte[] Audio = [0xE1];
    private static readonly byte[] SamplingFrequency = [0xB5];
    private static readonly byte[] Channels = [0x9F];
    private static readonly byte[] BitDepth = [0x62, 0x64];
    private static readonly byte[] Cluster = [0x1F, 0x43, 0xB6, 0x75];

    // The size "unknown", on one byte.
    private const byte UnknownSize = 0xFF;

    // The file's clock counts milliseconds: the scale is in nanoseconds per
    // tick and Duration is in ticks.
    private const ulong NanosecondsPerMillisecond = 1_000_000;

    public static void Write(string path, SampleFilm film)
    {
        var info = new List<byte[]>
        {
            Unsigned(TimestampScale, NanosecondsPerMillisecond),
            Float(Duration, film.DurationSeconds * 1000, wide: true),
        };
        if (film.Title is not null) info.Add(Text(Title, film.Title));
        info.Add(Text(MuxingApp, "Deckle sample"));
        info.Add(Text(WritingApp, "Deckle sample"));

        byte[] bytes =
        [
            .. Parent(EbmlHeader, Text(DocType, "matroska")),
            .. Segment,
            UnknownSize,
            .. Parent(Info, [.. info]),
            .. Parent(Tracks, [.. film.Tracks.Select(TrackBytes)]),
            // The start of the first Cluster, of unknown size, with nothing in it.
            .. Cluster,
            UnknownSize,
        ];
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, bytes);
    }

    private static byte[] TrackBytes(SampleTrack track)
    {
        var children = new List<byte[]>
        {
            Unsigned(TrackNumber, track.Number),
            Unsigned(TrackType, track.Type),
            Text(CodecId, track.CodecId),
        };
        if (track.Name is not null) children.Add(Text(Name, track.Name));
        if (track.Language is not null) children.Add(Text(Language, track.Language));
        if (track.Default is { } isDefault) children.Add(Unsigned(FlagDefault, isDefault ? 1UL : 0UL));
        if (track.Forced is { } isForced) children.Add(Unsigned(FlagForced, isForced ? 1UL : 0UL));
        if (track.Video is { } video)
            children.Add(Parent(Video, Unsigned(PixelWidth, video.Width), Unsigned(PixelHeight, video.Height)));
        if (track.Audio is { } audio)
        {
            var settings = new List<byte[]>();
            if (audio.SamplingFrequency is { } frequency)
                settings.Add(Float(SamplingFrequency, frequency, wide: !audio.SingleFloat));
            if (audio.Channels is { } channels) settings.Add(Unsigned(Channels, channels));
            if (audio.BitDepth is { } depth) settings.Add(Unsigned(BitDepth, depth));
            children.Add(Parent(Audio, [.. settings]));
        }
        return Parent(TrackEntry, [.. children]);
    }

    // An element with a known size, written on eight bytes: the marker byte
    // 0x01, then seven bytes of size, big endian.
    private static byte[] Element(byte[] id, byte[] content)
    {
        byte[] size = new byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(size, (ulong)content.Length);
        size[0] = 0x01;
        return [.. id, .. size, .. content];
    }

    private static byte[] Parent(byte[] id, params byte[][] children) => Element(id, [.. children.SelectMany(c => c)]);

    // The shortest big-endian form of the value, at least one byte.
    private static byte[] Unsigned(byte[] id, ulong value)
    {
        byte[] all = new byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(all, value);
        int first = Array.FindIndex(all, b => b != 0);
        return Element(id, first < 0 ? [0] : all[first..]);
    }

    private static byte[] Float(byte[] id, double value, bool wide)
    {
        byte[] content = new byte[wide ? 8 : 4];
        if (wide) BinaryPrimitives.WriteDoubleBigEndian(content, value);
        else BinaryPrimitives.WriteSingleBigEndian(content, (float)value);
        return Element(id, content);
    }

    private static byte[] Text(byte[] id, string value) => Element(id, Encoding.UTF8.GetBytes(value));
}

// What a sample file declares. A null leaves the field out of the file.
public sealed record SampleFilm(string? Title, double DurationSeconds, IReadOnlyList<SampleTrack> Tracks);

public sealed record SampleTrack(
    ulong Number,
    ulong Type,
    string CodecId,
    string? Name = null,
    string? Language = null,
    bool? Default = null,
    bool? Forced = null,
    SampleVideo? Video = null,
    SampleAudio? Audio = null);

public sealed record SampleVideo(ulong Width, ulong Height);

// An Audio element is written even when every value is null: the format then
// fills in 8000 Hz and one channel.
public sealed record SampleAudio(
    double? SamplingFrequency = null,
    ulong? Channels = null,
    ulong? BitDepth = null,
    bool SingleFloat = false);
