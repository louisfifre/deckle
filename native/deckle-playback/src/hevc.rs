use crate::{Error, Result};

const FIXED_LENGTH: usize = 23;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct HevcConfig {
    pub chroma_format: u8,
    pub bit_depth_luma: u8,
    pub bit_depth_chroma: u8,
    pub nal_length_size: u8,
}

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
