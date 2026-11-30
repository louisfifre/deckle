use std::fs::File;
use std::io::{BufReader, Read, Seek};
use std::path::Path;

use super::description::{DEFAULT_TIMESTAMP_SCALE, find_segment, read_ebml_header, read_info};
use super::ids;
use super::track::{ContentEncoding, TrackKind, read_tracks};
use crate::ebml::{ElementHeader, ElementReader, announced_length, size_value};
use crate::{Codec, Error, KeyFrame, Result};

/// The longest block this reader accepts. A UHD key frame takes a few
/// megabytes; a larger size comes from a damaged file and must not become a
/// memory request.
const MAX_BLOCK_LENGTH: u64 = 256 * 1024 * 1024;

/// The bit of a SimpleBlock's flags that marks a key frame.
const KEY_FRAME_FLAG: u8 = 0x80;

/// The bits of a block's flags that say several frames are packed in it.
const LACING_FLAGS: u8 = 0x06;

/// The first picture of a film that decodes on its own, and where it sits in
/// the film.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct FirstKeyFrame {
    /// The number of the video track the frame belongs to.
    pub track_number: u64,
    /// When the frame is shown, in nanoseconds from the start of the film.
    pub timestamp_ns: i64,
    pub frame: KeyFrame,
}

/// The first key frame of the video track of the Matroska file at `path`.
pub fn first_key_frame_file(path: &Path) -> Result<FirstKeyFrame> {
    first_key_frame(BufReader::new(File::open(path)?))
}

/// The first key frame of the video track of a Matroska file, from its bytes.
///
/// The walk goes through the Segment's elements in order and stops at the
/// first key frame of the video track, so the rest of the film is never read.
pub fn first_key_frame<R: Read + Seek>(source: R) -> Result<FirstKeyFrame> {
    let mut reader = ElementReader::new(source)?;
    let file_end = reader.length();

    read_ebml_header(&mut reader, file_end)?;
    let segment = find_segment(&mut reader, file_end)?;

    let mut timestamp_scale = DEFAULT_TIMESTAMP_SCALE;
    let mut video = None;
    while reader.position() < segment.end {
        let child = reader.read_header(segment.end)?;
        match child.id {
            ids::INFO => timestamp_scale = read_info(&mut reader, &child)?.1,
            ids::TRACKS => video = Some(read_video_track(&mut reader, &child, segment.start)?),
            ids::CLUSTER => {
                let video = video.as_ref().ok_or(Error::TracksNotFound)?;
                if let Some(found) = search_cluster(&mut reader, &child, video, timestamp_scale)? {
                    return Ok(found);
                }
            }
            _ => reader.skip(&child)?,
        }
    }

    Err(Error::Malformed { offset: segment.end, reason: "the video track holds no key frame" })
}

/// The video track of a file, once checked: what the walk needs to find its
/// frames and to hand them on.
struct VideoTrack {
    number: u64,
    codec: Codec,
    decoder_config: Vec<u8>,
    /// The bytes a header stripping removed from the front of each frame;
    /// empty when the frames are stored whole.
    stripped_header: Vec<u8>,
}

fn read_video_track<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    tracks: &ElementHeader,
    segment_start: u64,
) -> Result<VideoTrack> {
    let track = read_tracks(reader, tracks)?
        .into_iter()
        .find(|track| track.kind == TrackKind::Video)
        .ok_or(Error::Unsupported { reason: "the file holds no video track" })?;

    let codec = match track.codec_id.as_str() {
        "V_MPEGH/ISO/HEVC" => Codec::Hevc,
        "V_MPEG4/ISO/AVC" => Codec::Avc,
        _ => return Err(Error::Unsupported { reason: "the video track is neither HEVC nor AVC" }),
    };
    let stripped_header = match track.content_encoding {
        None => Vec::new(),
        Some(ContentEncoding::HeaderStripping(bytes)) => bytes,
        Some(ContentEncoding::Other) => {
            return Err(Error::Unsupported {
                reason: "the video track's frames are compressed or encrypted",
            });
        }
    };
    let decoder_config = track.codec_private.ok_or(Error::Malformed {
        offset: segment_start,
        reason: "the video track has no decoder configuration",
    })?;

    Ok(VideoTrack { number: track.number, codec, decoder_config, stripped_header })
}

/// Looks for the first key frame of the video track in one Cluster, the
/// stretch of media that holds a few seconds of blocks.
fn search_cluster<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    cluster: &ElementHeader,
    video: &VideoTrack,
    timestamp_scale: u64,
) -> Result<Option<FirstKeyFrame>> {
    // The format writes the Cluster Timestamp before the blocks that use it.
    let mut cluster_timestamp = 0;
    while reader.position() < cluster.end {
        let child = reader.read_header(cluster.end)?;
        let block = match child.id {
            ids::CLUSTER_TIMESTAMP => {
                cluster_timestamp = reader.read_unsigned(&child)?;
                continue;
            }
            ids::SIMPLE_BLOCK => {
                let content = reader.read_bytes(&child, MAX_BLOCK_LENGTH)?;
                let block = Block::parse(content, child.start)?;
                block.is_key_flagged().then_some(block)
            }
            ids::BLOCK_GROUP => read_key_block_of_group(reader, &child)?,
            _ => {
                reader.skip(&child)?;
                continue;
            }
        };
        let Some(block) = block.filter(|block| block.track_number == video.number) else {
            continue;
        };
        if block.flags & LACING_FLAGS != 0 {
            return Err(Error::Unsupported { reason: "the video frame is laced" });
        }

        let ticks = (cluster_timestamp as i64).saturating_add(i64::from(block.relative_timestamp));
        return Ok(Some(FirstKeyFrame {
            track_number: video.number,
            timestamp_ns: ticks.saturating_mul(timestamp_scale as i64),
            frame: KeyFrame {
                codec: video.codec,
                decoder_config: video.decoder_config.clone(),
                data: [video.stripped_header.as_slice(), &block.frame].concat(),
            },
        }));
    }
    Ok(None)
}

/// Reads a BlockGroup and answers its Block when it is a key frame: a block
/// that refers to no other block needs none to be decoded.
fn read_key_block_of_group<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    group: &ElementHeader,
) -> Result<Option<Block>> {
    let mut block = None;
    let mut has_reference = false;
    while reader.position() < group.end {
        let child = reader.read_header(group.end)?;
        match child.id {
            ids::BLOCK => {
                let content = reader.read_bytes(&child, MAX_BLOCK_LENGTH)?;
                block = Some(Block::parse(content, child.start)?);
            }
            ids::REFERENCE_BLOCK => {
                has_reference = true;
                reader.skip(&child)?;
            }
            _ => reader.skip(&child)?,
        }
    }
    Ok(block.filter(|_| !has_reference))
}

/// A SimpleBlock or a Block, cut into its parts.
struct Block {
    track_number: u64,
    /// Counted from the Cluster Timestamp, in the file's unit.
    relative_timestamp: i16,
    flags: u8,
    frame: Vec<u8>,
}

impl Block {
    /// A block opens with the track number, written like an element size, then
    /// the relative timestamp on two bytes, then one byte of flags.
    fn parse(mut content: Vec<u8>, offset: u64) -> Result<Block> {
        let damaged = |reason| Error::Malformed { offset, reason };
        let number_length = content
            .first()
            .and_then(|&first| announced_length(first))
            .ok_or_else(|| damaged("a block does not open with a track number"))?;
        let header_length = number_length + 3;
        if content.len() < header_length {
            return Err(damaged("a block is shorter than its header"));
        }
        let track_number = size_value(&content[..number_length])
            .ok_or_else(|| damaged("a block's track number is written as unknown"))?;
        let relative_timestamp =
            i16::from_be_bytes([content[number_length], content[number_length + 1]]);
        let flags = content[number_length + 2];
        let frame = content.split_off(header_length);
        Ok(Block { track_number, relative_timestamp, flags, frame })
    }

    /// Whether the flags of a SimpleBlock mark a key frame.
    fn is_key_flagged(&self) -> bool {
        self.flags & KEY_FRAME_FLAG != 0
    }
}
