use std::io::{Read, Seek};

use super::ids;
use crate::ebml::{ElementHeader, ElementReader};
use crate::{Error, Result};

/// What a track carries.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum TrackKind {
    Video,
    Audio,
    Subtitle,
    /// A kind this crate does not play, kept with the number the file wrote.
    Other(u64),
}

impl TrackKind {
    fn from_track_type(value: u64) -> Self {
        match value {
            1 => TrackKind::Video,
            2 => TrackKind::Audio,
            17 => TrackKind::Subtitle,
            other => TrackKind::Other(other),
        }
    }
}

/// One track of a file, as the file declares it.
///
/// Matroska gives a value to several fields when a file leaves them out. A
/// player must apply that value, and a person correcting a file must know the
/// file never wrote it. So such a field keeps what the file wrote, `None`
/// when it wrote nothing, and a method answers the value a player applies.
#[derive(Debug, Clone, PartialEq)]
pub struct Track {
    /// The number the media blocks use to say which track they belong to.
    pub number: u64,
    pub kind: TrackKind,
    /// The format of the track's content, as a Matroska codec identifier
    /// (`A_FLAC`, `V_MPEGH/ISO/HEVC`, `S_HDMV/PGS`).
    pub codec_id: String,
    /// A name a person gave the track ("Commentary").
    pub name: Option<String>,
    /// The language the file wrote. See [`Track::language`].
    pub written_language: Option<String>,
    /// The default flag the file wrote. See [`Track::is_default`].
    pub written_default: Option<bool>,
    /// The forced flag the file wrote. See [`Track::is_forced`].
    pub written_forced: Option<bool>,
    pub video: Option<VideoSettings>,
    pub audio: Option<AudioSettings>,
    /// What the codec needs before the first frame; for HEVC and AVC, the
    /// decoder configuration record.
    pub codec_private: Option<Vec<u8>>,
    /// How the track's frames were changed before being stored, when they
    /// were. See [`ContentEncoding`].
    pub content_encoding: Option<ContentEncoding>,
}

/// A change a writer made to every frame of a track before storing it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum ContentEncoding {
    /// The bytes every frame of the track opens with are written once, here,
    /// and removed from each frame to save room ("header stripping"). A
    /// reader puts them back in front of each frame.
    HeaderStripping(Vec<u8>),
    /// A real compression (zlib, bzlib, LZO), an encryption, or several
    /// changes in a row: the frames cannot be handed on as stored.
    Other,
}

/// The ContentCompAlgo value of a header stripping.
const HEADER_STRIPPING: u64 = 3;

/// The longest CodecPrivate this reader accepts: a decoder configuration
/// record takes a few hundred bytes.
const MAX_CODEC_PRIVATE_LENGTH: u64 = 1024 * 1024;

impl Track {
    /// The track's language. A file that writes none is read as English:
    /// that is the format's rule, and the reason so many tracks claim a
    /// language they do not speak.
    pub fn language(&self) -> &str {
        self.written_language.as_deref().unwrap_or("eng")
    }

    /// Whether a player should pick this track when the person chose none.
    /// A file that writes nothing marks the track as default.
    pub fn is_default(&self) -> bool {
        self.written_default.unwrap_or(true)
    }

    /// Whether the track must be shown even when the person asked for no
    /// subtitles: the lines of a foreign language spoken in the film.
    pub fn is_forced(&self) -> bool {
        self.written_forced.unwrap_or(false)
    }
}

/// The image settings of a video track.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct VideoSettings {
    /// Width of the stored image, in pixels.
    pub pixel_width: u64,
    /// Height of the stored image, in pixels.
    pub pixel_height: u64,
}

/// The sound settings of an audio track.
#[derive(Debug, Clone, Copy, PartialEq)]
pub struct AudioSettings {
    /// The sampling frequency the file wrote. See
    /// [`AudioSettings::sampling_frequency`].
    pub written_sampling_frequency: Option<f64>,
    /// Samples per second once decoded, when that differs from what is
    /// stored. HE-AAC stores the low half of the spectrum at half the rate
    /// and rebuilds the high half on decoding, so it plays at twice the rate
    /// it stores.
    pub output_sampling_frequency: Option<f64>,
    /// The channel count the file wrote. See [`AudioSettings::channels`].
    pub written_channels: Option<u64>,
    /// Bits per sample, when the format has a fixed number of them.
    pub bit_depth: Option<u64>,
}

impl AudioSettings {
    /// Samples per second, per channel, as the track stores them. A file that
    /// writes none is read as 8000 Hz: that is the format's rule.
    pub fn sampling_frequency(&self) -> f64 {
        self.written_sampling_frequency.unwrap_or(8000.0)
    }

    /// The number of channels. A file that writes none is read as one
    /// channel: that is the format's rule.
    pub fn channels(&self) -> u64 {
        self.written_channels.unwrap_or(1)
    }

    /// Samples per second the output receives.
    pub fn played_sampling_frequency(&self) -> f64 {
        self.output_sampling_frequency.unwrap_or(self.sampling_frequency())
    }
}

/// Reads the track list: one TrackEntry per track.
pub(super) fn read_tracks<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    tracks: &ElementHeader,
) -> Result<Vec<Track>> {
    let mut list = Vec::new();
    while reader.position() < tracks.end {
        let child = reader.read_header(tracks.end)?;
        if child.id == ids::TRACK_ENTRY {
            list.push(read_track(reader, &child)?);
        } else {
            reader.skip(&child)?;
        }
    }
    Ok(list)
}

fn read_track<R: Read + Seek>(reader: &mut ElementReader<R>, entry: &ElementHeader) -> Result<Track> {
    let mut number = None;
    let mut track_type = None;
    let mut codec_id = None;
    let mut name = None;
    let mut legacy_language = None;
    let mut bcp47_language = None;
    let mut written_default = None;
    let mut written_forced = None;
    let mut video = None;
    let mut audio = None;
    let mut codec_private = None;
    let mut content_encoding = None;

    while reader.position() < entry.end {
        let child = reader.read_header(entry.end)?;
        match child.id {
            ids::TRACK_NUMBER => number = Some(reader.read_unsigned(&child)?),
            ids::TRACK_TYPE => track_type = Some(reader.read_unsigned(&child)?),
            ids::CODEC_ID => codec_id = Some(reader.read_text(&child)?),
            ids::NAME => name = Some(reader.read_text(&child)?),
            ids::LANGUAGE => legacy_language = Some(reader.read_text(&child)?),
            ids::LANGUAGE_BCP47 => bcp47_language = Some(reader.read_text(&child)?),
            ids::FLAG_DEFAULT => written_default = Some(reader.read_unsigned(&child)? != 0),
            ids::FLAG_FORCED => written_forced = Some(reader.read_unsigned(&child)? != 0),
            ids::VIDEO => video = Some(read_video(reader, &child)?),
            ids::AUDIO => audio = Some(read_audio(reader, &child)?),
            ids::CODEC_PRIVATE => {
                codec_private = Some(reader.read_bytes(&child, MAX_CODEC_PRIVATE_LENGTH)?)
            }
            ids::CONTENT_ENCODINGS => {
                content_encoding = Some(read_content_encodings(reader, &child)?)
            }
            _ => reader.skip(&child)?,
        }
    }

    let missing = |reason| Error::Malformed { offset: entry.start, reason };
    Ok(Track {
        number: number.ok_or_else(|| missing("a track has no number"))?,
        kind: TrackKind::from_track_type(
            track_type.ok_or_else(|| missing("a track does not say what it carries"))?,
        ),
        codec_id: codec_id.ok_or_else(|| missing("a track does not name its format"))?,
        name,
        // A file may write the language twice, in the old three-letter form
        // and in the current one (BCP 47). The format says the current one
        // wins.
        written_language: bcp47_language.or(legacy_language),
        written_default,
        written_forced,
        video,
        audio,
        codec_private,
        content_encoding,
    })
}

/// Reads the changes made to a track's frames. Only one change, a header
/// stripping, is something this crate undoes; anything else is `Other`.
fn read_content_encodings<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    encodings: &ElementHeader,
) -> Result<ContentEncoding> {
    let mut found = Vec::new();
    while reader.position() < encodings.end {
        let child = reader.read_header(encodings.end)?;
        if child.id == ids::CONTENT_ENCODING {
            found.push(read_content_encoding(reader, &child)?);
        } else {
            reader.skip(&child)?;
        }
    }
    match found.as_slice() {
        [single] => Ok(single.clone()),
        _ => Ok(ContentEncoding::Other),
    }
}

fn read_content_encoding<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    encoding: &ElementHeader,
) -> Result<ContentEncoding> {
    let mut stripped = None;
    while reader.position() < encoding.end {
        let child = reader.read_header(encoding.end)?;
        if child.id == ids::CONTENT_COMPRESSION {
            stripped = read_stripped_header(reader, &child)?;
        } else {
            reader.skip(&child)?;
        }
    }
    Ok(stripped.map_or(ContentEncoding::Other, ContentEncoding::HeaderStripping))
}

/// The bytes a header stripping removed, or `None` for another compression.
fn read_stripped_header<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    compression: &ElementHeader,
) -> Result<Option<Vec<u8>>> {
    // The format reads a missing algorithm as 0, zlib.
    let mut algorithm = 0;
    let mut settings = Vec::new();
    while reader.position() < compression.end {
        let child = reader.read_header(compression.end)?;
        match child.id {
            ids::CONTENT_COMP_ALGO => algorithm = reader.read_unsigned(&child)?,
            ids::CONTENT_COMP_SETTINGS => {
                settings = reader.read_bytes(&child, MAX_CODEC_PRIVATE_LENGTH)?
            }
            _ => reader.skip(&child)?,
        }
    }
    Ok((algorithm == HEADER_STRIPPING).then_some(settings))
}

fn read_video<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    video: &ElementHeader,
) -> Result<VideoSettings> {
    let mut settings = VideoSettings { pixel_width: 0, pixel_height: 0 };
    while reader.position() < video.end {
        let child = reader.read_header(video.end)?;
        match child.id {
            ids::PIXEL_WIDTH => settings.pixel_width = reader.read_unsigned(&child)?,
            ids::PIXEL_HEIGHT => settings.pixel_height = reader.read_unsigned(&child)?,
            _ => reader.skip(&child)?,
        }
    }
    Ok(settings)
}

fn read_audio<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    audio: &ElementHeader,
) -> Result<AudioSettings> {
    let mut settings = AudioSettings {
        written_sampling_frequency: None,
        output_sampling_frequency: None,
        written_channels: None,
        bit_depth: None,
    };
    while reader.position() < audio.end {
        let child = reader.read_header(audio.end)?;
        match child.id {
            ids::SAMPLING_FREQUENCY => {
                settings.written_sampling_frequency = Some(reader.read_float(&child)?)
            }
            ids::OUTPUT_SAMPLING_FREQUENCY => {
                settings.output_sampling_frequency = Some(reader.read_float(&child)?)
            }
            ids::CHANNELS => settings.written_channels = Some(reader.read_unsigned(&child)?),
            ids::BIT_DEPTH => settings.bit_depth = Some(reader.read_unsigned(&child)?),
            _ => reader.skip(&child)?,
        }
    }
    Ok(settings)
}
