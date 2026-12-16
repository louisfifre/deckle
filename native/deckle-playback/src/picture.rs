#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Chroma {
    Monochrome,
    Yuv420,
    Yuv422,
    Yuv444,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct PixelFormat {
    pub chroma: Chroma,
    pub bit_depth: u8,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Picture {
    pub width: u32,
    pub height: u32,
    pub format: PixelFormat,
    pub samples: Vec<u8>,
}

impl PixelFormat {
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
        assert_eq!(format.samples_len(5, 3), 15 + 2 * 6);
    }

    #[test]
    fn ten_bits_take_two_bytes_a_sample() {
        let format = PixelFormat { chroma: Chroma::Monochrome, bit_depth: 10 };
        assert_eq!(format.samples_len(4, 4), 32);
    }
}
