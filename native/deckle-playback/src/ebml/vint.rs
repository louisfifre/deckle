pub(super) const MAX_ID_LENGTH: usize = 4;

pub(super) const MAX_SIZE_LENGTH: usize = 8;

pub(crate) fn announced_length(first_byte: u8) -> Option<usize> {
    if first_byte == 0 {
        None
    } else {
        Some(first_byte.leading_zeros() as usize + 1)
    }
}

pub(super) fn id_value(bytes: &[u8]) -> u32 {
    debug_assert!(bytes.len() <= MAX_ID_LENGTH);
    bytes.iter().fold(0, |value, &byte| (value << 8) | u32::from(byte))
}

pub(crate) fn size_value(bytes: &[u8]) -> Option<u64> {
    debug_assert!(!bytes.is_empty() && bytes.len() <= MAX_SIZE_LENGTH);
    let length = bytes.len();
    let marker_removed = u64::from(bytes[0]) & (0xFF >> length);
    let value = bytes[1..]
        .iter()
        .fold(marker_removed, |value, &byte| (value << 8) | u64::from(byte));
    let all_ones = (1u64 << (7 * length)) - 1;
    if value == all_ones { None } else { Some(value) }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn first_byte_announces_the_length() {
        assert_eq!(announced_length(0b1000_0000), Some(1));
        assert_eq!(announced_length(0b0100_0000), Some(2));
        assert_eq!(announced_length(0b0001_1010), Some(4));
        assert_eq!(announced_length(0b0000_0001), Some(8));
        assert_eq!(announced_length(0), None);
    }

    #[test]
    fn identifier_keeps_its_length_marker() {
        assert_eq!(id_value(&[0x1A, 0x45, 0xDF, 0xA3]), 0x1A45_DFA3);
        assert_eq!(id_value(&[0xAE]), 0xAE);
    }

    #[test]
    fn size_drops_its_length_marker() {
        assert_eq!(size_value(&[0x81]), Some(1));
        assert_eq!(size_value(&[0x40, 0x02]), Some(2));
        assert_eq!(size_value(&[0x01, 0, 0, 0, 0, 0, 0x01, 0x00]), Some(256));
    }

    #[test]
    fn size_of_all_ones_means_unknown() {
        assert_eq!(size_value(&[0xFF]), None);
        assert_eq!(size_value(&[0x01, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF]), None);
        assert_eq!(size_value(&[0xFE]), Some(126));
    }
}
