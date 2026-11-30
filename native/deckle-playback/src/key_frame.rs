//! A key frame: a compressed picture that decodes on its own.
//!
//! This is what the reading of a container hands to a decoder. A Matroska
//! film and an HEIC photo both end in this shape, so the decoder that comes
//! next has one thing to take, whatever file it came from, and can be
//! replaced without touching the readers.

/// The compression method of a picture.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Codec {
    /// H.265, used by UHD films and HEIC photos.
    Hevc,
    /// H.264, used by Blu-ray films.
    Avc,
}

/// A compressed picture that needs no other picture to be decoded, with what
/// its decoder must be given before it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct KeyFrame {
    pub codec: Codec,
    /// The decoder configuration record, exactly as the container stores it:
    /// an `HEVCDecoderConfigurationRecord` (the `hvcC` of ISO/IEC 14496-15)
    /// for HEVC, an `AVCDecoderConfigurationRecord` (`avcC`) for AVC. It
    /// carries the parameter sets (size, bit depth, how pictures are cut)
    /// and the length of the size field in front of each NAL unit.
    pub decoder_config: Vec<u8>,
    /// The picture itself: its NAL units (Network Abstraction Layer units,
    /// the small packets an H.264 or H.265 stream is cut into: one for each
    /// parameter set, one or more for each slice of the picture), each
    /// preceded by its length in bytes, as the container stores them.
    pub data: Vec<u8>,
}
