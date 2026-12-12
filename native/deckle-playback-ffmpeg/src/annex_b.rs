//! Turns a key frame into a raw H.264 or H.265 stream (Annex B of both
//! standards), the form ffmpeg reads with no container around it.
//!
//! A container stores each NAL unit behind its length, and the parameter sets
//! once, in the decoder configuration record. A raw stream instead puts a
//! start code, the bytes 00 00 00 01, in front of each NAL unit, and the
//! parameter sets in front of the picture. The NAL units themselves are the
//! same bytes in both forms.

use deckle_playback::{Codec, Error, KeyFrame, Result};

const START_CODE: [u8; 4] = [0, 0, 0, 1];

/// The parameter sets of the record, then each NAL unit of the picture, each
/// behind a start code.
pub fn annex_b(key_frame: &KeyFrame) -> Result<Vec<u8>> {
    let mut record = key_frame.decoder_config.as_slice();
    let (parameter_sets, length_size) = match key_frame.codec {
        Codec::Hevc => hvcc(&mut record)?,
        Codec::Avc => avcc(&mut record)?,
    };
    let mut stream = Vec::new();
    for unit in parameter_sets {
        stream.extend_from_slice(&START_CODE);
        stream.extend_from_slice(unit);
    }
    let mut picture = key_frame.data.as_slice();
    while !picture.is_empty() {
        let length = uint(take(&mut picture, length_size)?);
        stream.extend_from_slice(&START_CODE);
        stream.extend_from_slice(take(&mut picture, length)?);
    }
    Ok(stream)
}

/// An `HEVCDecoderConfigurationRecord`: 21 bytes the decoder reads again from
/// the parameter sets, the size of the length fields in the low two bits of
/// byte 21, then arrays of NAL units, each array behind its NAL unit type and
/// its count. Layout read from FFmpeg's `hvcc_write` (libavformat/hevc.c).
fn hvcc<'a>(record: &mut &'a [u8]) -> Result<(Vec<&'a [u8]>, usize)> {
    take(record, 21)?;
    let length_size = (take(record, 1)?[0] & 0b11) as usize + 1;
    let arrays = take(record, 1)?[0];
    let mut units = Vec::new();
    for _ in 0..arrays {
        take(record, 1)?;
        let count = uint(take(record, 2)?);
        for _ in 0..count {
            let length = uint(take(record, 2)?);
            units.push(take(record, length)?);
        }
    }
    Ok((units, length_size))
}

/// An `AVCDecoderConfigurationRecord`: 4 bytes of profile and level, the size
/// of the length fields in the low two bits of byte 4, the count of sequence
/// parameter sets in the low five bits of byte 5 and the sets, then the count
/// of picture parameter sets and the sets. Layout read from FFmpeg's
/// `ff_isom_write_avcc` (libavformat/avc.c). What may follow (chroma format
/// and bit depth, for the high profiles) repeats the sequence parameter set.
fn avcc<'a>(record: &mut &'a [u8]) -> Result<(Vec<&'a [u8]>, usize)> {
    take(record, 4)?;
    let length_size = (take(record, 1)?[0] & 0b11) as usize + 1;
    let sequence_sets = take(record, 1)?[0] & 0b1_1111;
    let mut units = Vec::new();
    for _ in 0..sequence_sets {
        let length = uint(take(record, 2)?);
        units.push(take(record, length)?);
    }
    let picture_sets = take(record, 1)?[0];
    for _ in 0..picture_sets {
        let length = uint(take(record, 2)?);
        units.push(take(record, length)?);
    }
    Ok((units, length_size))
}

/// The next `count` bytes, moving `bytes` past them.
fn take<'a>(bytes: &mut &'a [u8], count: usize) -> Result<&'a [u8]> {
    if bytes.len() < count {
        return Err(Error::Decode { reason: "the key frame or its decoder configuration is cut short".into() });
    }
    let (taken, rest) = bytes.split_at(count);
    *bytes = rest;
    Ok(taken)
}

/// A big-endian unsigned integer of one to four bytes.
fn uint(bytes: &[u8]) -> usize {
    bytes.iter().fold(0, |value, &byte| value << 8 | byte as usize)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn puts_the_parameter_sets_then_each_unit_behind_a_start_code() {
        // An avcC with 4-byte lengths, one SPS (AA BB) and one PPS (CC).
        let decoder_config = vec![1, 100, 0, 40, 0xFF, 0xE1, 0, 2, 0xAA, 0xBB, 1, 0, 1, 0xCC];
        // Two NAL units: 11 22 and 33.
        let data = vec![0, 0, 0, 2, 0x11, 0x22, 0, 0, 0, 1, 0x33];
        let stream = annex_b(&KeyFrame { codec: Codec::Avc, decoder_config, data }).unwrap();
        assert_eq!(
            stream,
            [0, 0, 0, 1, 0xAA, 0xBB, 0, 0, 0, 1, 0xCC, 0, 0, 0, 1, 0x11, 0x22, 0, 0, 0, 1, 0x33]
        );
    }

    #[test]
    fn a_unit_longer_than_the_picture_is_refused() {
        let decoder_config = vec![1, 100, 0, 40, 0xFF, 0xE0, 0];
        let data = vec![0, 0, 0, 9, 0x11];
        let result = annex_b(&KeyFrame { codec: Codec::Avc, decoder_config, data });
        assert!(matches!(result, Err(Error::Decode { .. })));
    }
}
