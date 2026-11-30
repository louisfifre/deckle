//! HEVC decoder configuration record (hvcC): what it says about the pictures.
//!
//! A container stores the parameter sets of an HEVC stream (the size of the
//! pictures, their bit depth, how they are cut) once, in a record next to the
//! stream, instead of repeating them in front of every picture. The record
//! opens with a fixed part of 23 bytes that sums the stream up, then lists the
//! parameter sets themselves. This module reads the fixed part only.
//!
//! Specification: ISO/IEC 14496-15, not read here; the layout follows the
//! one FFmpeg writes (`hvcc_write` in libavformat/hevc.c), and the films of
//! the maintainer's drive confirm it: their 10-bit tracks read as 10 bits.

use crate::{Error, Result};

/// The length of the fixed part of the record.
const FIXED_LENGTH: usize = 23;

/// What the fixed part of an hvcC record says about the pictures.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct HevcConfig {
    /// How the colour is sampled, as the record writes it: 0 is monochrome,
    /// 1 is 4:2:0, 2 is 4:2:2, 3 is 4:4:4.
    pub chroma_format: u8,
    /// Bits per sample of the brightness.
    pub bit_depth_luma: u8,
    /// Bits per sample of the colour.
    pub bit_depth_chroma: u8,
    /// The length in bytes (1 to 4) of the size field in front of each NAL
    /// unit of a picture.
    pub nal_length_size: u8,
}

/// Reads the fixed part of an hvcC record.
pub fn parse(record: &[u8]) -> Result<HevcConfig> {
    if record.len() < FIXED_LENGTH {
        return Err(Error::Malformed {
            offset: 0,
            reason: "a decoder configuration record is shorter than its fixed part",
        });
    }
    Ok(HevcConfig {
        chroma_format: record[16] & 0b11,
        bit_depth_luma: (record[17] & 0b111) + 8,
        bit_depth_chroma: (record[18] & 0b111) + 8,
        nal_length_size: (record[21] & 0b11) + 1,
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A record for 4:2:0, 10 bits for the brightness, 8 for the colour, and
    /// a size field of four bytes. The bits above each value are set, as
    /// writers reserve them with ones.
    fn record() -> [u8; 23] {
        let mut record = [0u8; 23];
        record[0] = 1;
        record[16] = 0b1111_1101;
        record[17] = 0b1111_1010;
        record[18] = 0b1111_1000;
        record[21] = 0b1111_1111;
        record
    }

    #[test]
    fn fixed_part_is_read() {
        assert_eq!(
            parse(&record()).unwrap(),
            HevcConfig {
                chroma_format: 1,
                bit_depth_luma: 10,
                bit_depth_chroma: 8,
                nal_length_size: 4,
            }
        );
    }

    #[test]
    fn record_cut_short_is_refused() {
        assert!(matches!(parse(&record()[..22]), Err(Error::Malformed { offset: 0, .. })));
    }
}
