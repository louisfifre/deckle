//! A decoded picture: what a decoder gives back for a key frame.
//!
//! The decoder's boundary is one signature, `fn(&KeyFrame) -> Result<Picture>`.
//! Today FFmpeg fills it (crate `deckle-playback-ffmpeg`); a decoder written
//! here can fill it later without touching the callers. H.264 and H.265 fix
//! the decoded picture exactly ("numerically identical cropped decoded output
//! pictures", H.265 clause 8.1.1; "numerically identical results", H.264
//! clause 8), so two decoders of the same key frame are compared with `==`.

/// How the colour samples are spread against the brightness samples.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Chroma {
    /// Brightness only, no colour plane.
    Monochrome,
    /// One colour sample for each square of 2 × 2 pixels.
    Yuv420,
    /// One colour sample for each pair of pixels side by side.
    Yuv422,
    /// One colour sample for each pixel.
    Yuv444,
}

/// The shape of the samples: how colour is spread, and how many bits each
/// sample holds (8 for common video, 10 for HDR).
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct PixelFormat {
    pub chroma: Chroma,
    pub bit_depth: u8,
}

/// A decoded picture, cropped to its display size, before any colour
/// conversion: the samples the standard defines, nothing added.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Picture {
    pub width: u32,
    pub height: u32,
    pub format: PixelFormat,
    /// The planes one after the other: brightness (Y), then the two colour
    /// planes (Cb, Cr) unless monochrome. Each plane is its rows top to
    /// bottom with no padding. A sample takes one byte at 8 bits, two bytes
    /// little-endian above.
    pub samples: Vec<u8>,
}

impl PixelFormat {
    /// How many bytes the samples of a picture of this size take.
    pub fn samples_len(self, width: u32, height: u32) -> usize {
        let (width, height) = (width as usize, height as usize);
        let chroma_plane = match self.chroma {
            Chroma::Monochrome => 0,
            Chroma::Yuv420 => width.div_ceil(2) * height.div_ceil(2),
            Chroma::Yuv422 => width.div_ceil(2) * height,
            Chroma::Yuv444 => width * height,
        };
        let bytes_per_sample = if self.bit_depth > 8 { 2 } else { 1 };
        (width * height + 2 * chroma_plane) * bytes_per_sample
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn an_odd_size_rounds_the_colour_planes_up() {
        let format = PixelFormat { chroma: Chroma::Yuv420, bit_depth: 8 };
        // 5 × 3 brightness samples, then two colour planes of 3 × 2.
        assert_eq!(format.samples_len(5, 3), 15 + 2 * 6);
    }

    #[test]
    fn ten_bits_take_two_bytes_a_sample() {
        let format = PixelFormat { chroma: Chroma::Monochrome, bit_depth: 10 };
        assert_eq!(format.samples_len(4, 4), 32);
    }
}
