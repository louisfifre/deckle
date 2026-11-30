//! Decodes the first key frame of a film, or the picture of an HEIC photo,
//! and writes it to a file you can open.
//!
//!     picture <file> <out.png | out.y4m>
//!
//! A file ending in .heic or .heif is read as a photo (its first tile, for a
//! photo cut into a grid), any other as a Matroska film. `.y4m` keeps the
//! decoded samples exactly; `.png` asks ffmpeg to convert them to colours a
//! picture viewer shows.

use std::env;
use std::path::Path;
use std::process::{Command, ExitCode, Stdio};

use deckle_playback::{Error, Result, heif, matroska};
use deckle_playback_ffmpeg::{decode, y4m};

fn main() -> ExitCode {
    let arguments: Vec<String> = env::args().skip(1).collect();
    let [path, out] = arguments.as_slice() else {
        eprintln!("usage: picture <file> <out.png | out.y4m>");
        return ExitCode::from(2);
    };
    match run(Path::new(path), Path::new(out)) {
        Ok(()) => ExitCode::SUCCESS,
        Err(error) => {
            eprintln!("{error}");
            ExitCode::FAILURE
        }
    }
}

fn run(path: &Path, out: &Path) -> Result<()> {
    let is = |path: &Path, extensions: &[&str]| {
        path.extension().is_some_and(|found| extensions.iter().any(|wanted| found.eq_ignore_ascii_case(wanted)))
    };
    let key_frame = if is(path, &["heic", "heif"]) {
        heif::primary_picture_file(path)?.tiles.swap_remove(0)
    } else {
        matroska::first_key_frame_file(path)?.frame
    };
    let picture = decode(&key_frame)?;
    println!("size: {}x{}", picture.width, picture.height);
    println!("format: {:?}, {} bits", picture.format.chroma, picture.format.bit_depth);

    let stream = y4m::write(&picture);
    if is(out, &["y4m"]) {
        return Ok(std::fs::write(out, stream)?);
    }
    let mut png = Command::new("ffmpeg")
        .args(["-hide_banner", "-loglevel", "error", "-y", "-f", "yuv4mpegpipe", "-i", "pipe:0"])
        .arg(out)
        .stdin(Stdio::piped())
        .spawn()?;
    std::io::Write::write_all(&mut png.stdin.take().expect("stdin is piped"), &stream)?;
    match png.wait()?.success() {
        true => Ok(()),
        false => Err(Error::Decode { reason: "ffmpeg could not write the picture file".into() }),
    }
}
