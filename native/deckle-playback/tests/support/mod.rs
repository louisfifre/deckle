//! Writes small Matroska files in memory, so that each test states the exact
//! bytes it gives the reader.

#![allow(dead_code)]

pub const EBML_HEADER: &[u8] = &[0x1A, 0x45, 0xDF, 0xA3];
pub const DOC_TYPE: &[u8] = &[0x42, 0x82];
pub const SEGMENT: &[u8] = &[0x18, 0x53, 0x80, 0x67];
pub const INFO: &[u8] = &[0x15, 0x49, 0xA9, 0x66];
pub const TIMESTAMP_SCALE: &[u8] = &[0x2A, 0xD7, 0xB1];
pub const DURATION: &[u8] = &[0x44, 0x89];
pub const TITLE: &[u8] = &[0x7B, 0xA9];
pub const TRACKS: &[u8] = &[0x16, 0x54, 0xAE, 0x6B];
pub const TRACK_ENTRY: &[u8] = &[0xAE];
pub const TRACK_NUMBER: &[u8] = &[0xD7];
pub const TRACK_TYPE: &[u8] = &[0x83];
pub const FLAG_DEFAULT: &[u8] = &[0x88];
pub const FLAG_FORCED: &[u8] = &[0x55, 0xAA];
pub const NAME: &[u8] = &[0x53, 0x6E];
pub const LANGUAGE: &[u8] = &[0x22, 0xB5, 0x9C];
pub const LANGUAGE_BCP47: &[u8] = &[0x22, 0xB5, 0x9D];
pub const CODEC_ID: &[u8] = &[0x86];
pub const VIDEO: &[u8] = &[0xE0];
pub const PIXEL_WIDTH: &[u8] = &[0xB0];
pub const PIXEL_HEIGHT: &[u8] = &[0xBA];
pub const AUDIO: &[u8] = &[0xE1];
pub const SAMPLING_FREQUENCY: &[u8] = &[0xB5];
pub const OUTPUT_SAMPLING_FREQUENCY: &[u8] = &[0x78, 0xB5];
pub const CHANNELS: &[u8] = &[0x9F];
pub const BIT_DEPTH: &[u8] = &[0x62, 0x64];
pub const CLUSTER: &[u8] = &[0x1F, 0x43, 0xB6, 0x75];
pub const CODEC_PRIVATE: &[u8] = &[0x63, 0xA2];
pub const CONTENT_ENCODINGS: &[u8] = &[0x6D, 0x80];
pub const CONTENT_ENCODING: &[u8] = &[0x62, 0x40];
pub const CONTENT_COMPRESSION: &[u8] = &[0x50, 0x34];
pub const CONTENT_COMP_ALGO: &[u8] = &[0x42, 0x54];
pub const CONTENT_COMP_SETTINGS: &[u8] = &[0x42, 0x55];
pub const CLUSTER_TIMESTAMP: &[u8] = &[0xE7];
pub const SIMPLE_BLOCK: &[u8] = &[0xA3];
pub const BLOCK_GROUP: &[u8] = &[0xA0];
pub const BLOCK: &[u8] = &[0xA1];
pub const REFERENCE_BLOCK: &[u8] = &[0xFB];
pub const VOID: &[u8] = &[0xEC];

/// The size "unknown", on one byte.
pub const UNKNOWN_SIZE: &[u8] = &[0xFF];

/// An element with a known size, written on eight bytes.
pub fn element(id: &[u8], content: &[u8]) -> Vec<u8> {
    let mut bytes = id.to_vec();
    let size = content.len() as u64;
    assert!(size < (1 << 56) - 1);
    bytes.push(0x01);
    bytes.extend_from_slice(&size.to_be_bytes()[1..]);
    bytes.extend_from_slice(content);
    bytes
}

/// An element that holds other elements.
pub fn parent(id: &[u8], children: &[Vec<u8>]) -> Vec<u8> {
    element(id, &children.concat())
}

pub fn unsigned(id: &[u8], value: u64) -> Vec<u8> {
    let bytes = value.to_be_bytes();
    let first = bytes.iter().position(|&byte| byte != 0).unwrap_or(7);
    element(id, &bytes[first..])
}

pub fn float(id: &[u8], value: f64) -> Vec<u8> {
    element(id, &value.to_be_bytes())
}

pub fn text(id: &[u8], value: &str) -> Vec<u8> {
    element(id, value.as_bytes())
}

/// The header that opens a file of the given type.
pub fn header(doc_type: &str) -> Vec<u8> {
    parent(EBML_HEADER, &[text(DOC_TYPE, doc_type)])
}

/// A whole file: the Matroska header, then a Segment holding `children`.
pub fn matroska_file(children: &[Vec<u8>]) -> Vec<u8> {
    [header("matroska"), parent(SEGMENT, children)].concat()
}

/// The content of a SimpleBlock or a Block: the track number (below 127, on
/// one byte), the timestamp relative to the Cluster, the flags, the frame.
pub fn block_content(track_number: u8, relative_timestamp: i16, flags: u8, frame: &[u8]) -> Vec<u8> {
    let mut bytes = vec![0x80 | track_number];
    bytes.extend_from_slice(&relative_timestamp.to_be_bytes());
    bytes.push(flags);
    bytes.extend_from_slice(frame);
    bytes
}

/// The three elements every track must write.
pub fn track(number: u64, track_type: u64, codec_id: &str, more: &[Vec<u8>]) -> Vec<u8> {
    let mut children = vec![
        unsigned(TRACK_NUMBER, number),
        unsigned(TRACK_TYPE, track_type),
        text(CODEC_ID, codec_id),
    ];
    children.extend_from_slice(more);
    parent(TRACK_ENTRY, &children)
}
