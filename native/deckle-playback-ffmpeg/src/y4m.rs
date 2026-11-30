//! YUV4MPEG, the plainest file of decoded pictures: one line of text that says
//! the size and the pixel format, then for each picture a line `FRAME` and
//! its samples, plane after plane, exactly as `Picture` holds them. ffmpeg
//! writes it with no conversion, and ffmpeg, ffplay and mpv open it.
//!
//! The header line reads, for example, `YUV4MPEG2 W64 H64 F25:1 Ip A1:1
//! C420p10 XYSCSS=420P10`: width, height, frame rate, interlacing, pixel
//! aspect, colour space. Only W, H and C matter here. The values of C are the
//! ones ffmpeg writes (libavformat/yuv4mpegenc.c): `420jpeg` (and the other
//! 4:2:0 placements `420mpeg2`, `420paldv`), `422`, `444`, `mono`, followed
//! by `p10`, `p12`... above 8 bits (`mono10`, `mono12`... for monochrome).

use deckle_playback::{Chroma, Error, Picture, PixelFormat, Result};

/// Reads the first picture of a YUV4MPEG stream.
pub fn read(bytes: &[u8]) -> Result<Picture> {
    let (header, rest) = line(bytes)?;
    let mut fields = header.split(' ');
    if fields.next() != Some("YUV4MPEG2") {
        return Err(malformed("it does not start with YUV4MPEG2"));
    }
    let (mut width, mut height, mut colour) = (None, None, "420jpeg");
    for field in fields {
        match field.split_at_checked(1) {
            Some(("W", value)) => width = value.parse().ok(),
            Some(("H", value)) => height = value.parse().ok(),
            Some(("C", value)) => colour = value,
            _ => {}
        }
    }
    let (Some(width), Some(height)) = (width, height) else {
        return Err(malformed("the header gives no width or height"));
    };
    let format = pixel_format(colour)?;

    let (frame, samples) = line(rest)?;
    if !frame.starts_with("FRAME") {
        return Err(malformed("no FRAME follows the header"));
    }
    let length = format.samples_len(width, height);
    if samples.len() < length {
        return Err(malformed("the picture is cut short"));
    }
    Ok(Picture { width, height, format, samples: samples[..length].to_vec() })
}

/// Writes one picture as a YUV4MPEG stream.
pub fn write(picture: &Picture) -> Vec<u8> {
    let PixelFormat { chroma, bit_depth } = picture.format;
    let colour = match (chroma, bit_depth) {
        (Chroma::Monochrome, 8) => "mono".to_string(),
        (Chroma::Monochrome, depth) => format!("mono{depth}"),
        (Chroma::Yuv420, 8) => "420jpeg".to_string(),
        (Chroma::Yuv420, depth) => format!("420p{depth}"),
        (Chroma::Yuv422, 8) => "422".to_string(),
        (Chroma::Yuv422, depth) => format!("422p{depth}"),
        (Chroma::Yuv444, 8) => "444".to_string(),
        (Chroma::Yuv444, depth) => format!("444p{depth}"),
    };
    let header = format!("YUV4MPEG2 W{} H{} F25:1 Ip A1:1 C{colour}\nFRAME\n", picture.width, picture.height);
    [header.as_bytes(), &picture.samples].concat()
}

fn pixel_format(colour: &str) -> Result<PixelFormat> {
    let (chroma, depth) = if let Some(depth) = colour.strip_prefix("mono") {
        (Chroma::Monochrome, depth)
    } else if let Some(placement) = colour.strip_prefix("420") {
        let depth = placement.strip_prefix('p').unwrap_or("");
        (Chroma::Yuv420, if ["jpeg", "mpeg2", "paldv"].contains(&depth) { "" } else { depth })
    } else if let Some(depth) = colour.strip_prefix("422") {
        (Chroma::Yuv422, depth.trim_start_matches('p'))
    } else if let Some(depth) = colour.strip_prefix("444") {
        (Chroma::Yuv444, depth.trim_start_matches('p'))
    } else {
        return Err(malformed("the colour space is not one a picture of ours has"));
    };
    let bit_depth = match depth {
        "" => 8,
        depth => depth.parse().map_err(|_| malformed("the colour space is not one a picture of ours has"))?,
    };
    Ok(PixelFormat { chroma, bit_depth })
}

/// The text up to the next line feed, and the bytes after it.
fn line(bytes: &[u8]) -> Result<(&str, &[u8])> {
    let end = bytes.iter().position(|&byte| byte == b'\n').ok_or_else(|| malformed("a line has no end"))?;
    let text = std::str::from_utf8(&bytes[..end]).map_err(|_| malformed("a header line is not text"))?;
    Ok((text, &bytes[end + 1..]))
}

fn malformed(why: &str) -> Error {
    Error::Decode { reason: format!("ffmpeg's YUV4MPEG output is not understood: {why}") }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn reads_what_it_writes_at_every_format() {
        for (chroma, bit_depth) in [
            (Chroma::Yuv420, 8),
            (Chroma::Yuv420, 10),
            (Chroma::Yuv422, 8),
            (Chroma::Yuv444, 12),
            (Chroma::Monochrome, 8),
            (Chroma::Monochrome, 10),
        ] {
            let format = PixelFormat { chroma, bit_depth };
            let samples = (0..format.samples_len(3, 2)).map(|i| i as u8).collect();
            let picture = Picture { width: 3, height: 2, format, samples };
            assert_eq!(read(&write(&picture)).unwrap(), picture);
        }
    }

    #[test]
    fn reads_the_header_ffmpeg_writes_for_ten_bits() {
        let mut bytes = b"YUV4MPEG2 W2 H2 F25:1 Ip A1:1 C420p10 XYSCSS=420P10\nFRAME\n".to_vec();
        bytes.extend([7; 12]);
        let picture = read(&bytes).unwrap();
        assert_eq!(picture.format, PixelFormat { chroma: Chroma::Yuv420, bit_depth: 10 });
        assert_eq!(picture.samples.len(), 12);
    }

    #[test]
    fn a_short_picture_is_refused() {
        let bytes = b"YUV4MPEG2 W2 H2 C420jpeg\nFRAME\n\x01\x02".to_vec();
        assert!(matches!(read(&bytes), Err(Error::Decode { .. })));
    }
}
