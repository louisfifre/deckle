use deckle_playback::{Codec, Error, KeyFrame, Result};

const START_CODE: [u8; 4] = [0, 0, 0, 1];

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

fn take<'a>(bytes: &mut &'a [u8], count: usize) -> Result<&'a [u8]> {
    if bytes.len() < count {
        return Err(Error::Decode { reason: "the key frame or its decoder configuration is cut short".into() });
    }
    let (taken, rest) = bytes.split_at(count);
    *bytes = rest;
    Ok(taken)
}

fn uint(bytes: &[u8]) -> usize {
    bytes.iter().fold(0, |value, &byte| value << 8 | byte as usize)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn puts_the_parameter_sets_then_each_unit_behind_a_start_code() {
        let decoder_config = vec![1, 100, 0, 40, 0xFF, 0xE1, 0, 2, 0xAA, 0xBB, 1, 0, 1, 0xCC];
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
