//! Prints the first key frame of a film or of an HEIC photo.
//!
//!     key_frame <file> [--out <path>]
//!
//! A file ending in .heic or .heif is read as a photo, any other as a
//! Matroska film. Each line reads `name: value`. `--out` writes the key
//! frame's compressed bytes to a file (the first tile, for a photo), for a
//! script that compares them with another tool's.

use std::env;
use std::ffi::OsString;
use std::path::Path;
use std::process::ExitCode;

use deckle_playback::heif::{self, Colour};
use deckle_playback::hevc::{self, HevcConfig};
use deckle_playback::{Codec, KeyFrame, Result, matroska};

fn main() -> ExitCode {
    let arguments: Vec<OsString> = env::args_os().skip(1).collect();
    let (path, out) = match arguments.as_slice() {
        [path] => (path, None),
        [path, flag, out] if flag == "--out" => (path, Some(out)),
        _ => {
            eprintln!("usage: key_frame <file> [--out <path>]");
            return ExitCode::from(2);
        }
    };

    let path = Path::new(path);
    let is_photo = path
        .extension()
        .is_some_and(|extension| extension.eq_ignore_ascii_case("heic") || extension.eq_ignore_ascii_case("heif"));
    let result = if is_photo { photo(path, out) } else { film(path, out) };
    match result {
        Ok(()) => ExitCode::SUCCESS,
        Err(error) => {
            eprintln!("{error}");
            ExitCode::FAILURE
        }
    }
}

fn film(path: &Path, out: Option<&OsString>) -> Result<()> {
    let found = matroska::first_key_frame_file(path)?;
    println!("track: {}", found.track_number);
    println!("codec: {}", codec(&found.frame));
    println!("timestamp: {:.3}", found.timestamp_ns as f64 / 1e9);
    println!("frame bytes: {}", found.frame.data.len());
    println!("config bytes: {}", found.frame.decoder_config.len());
    print_config(&found.frame)?;
    write(out, &found.frame)
}

fn photo(path: &Path, out: Option<&OsString>) -> Result<()> {
    let picture = heif::primary_picture_file(path)?;
    println!("size: {}x{}", picture.width, picture.height);
    println!("rotation: {}", picture.rotation_degrees);
    match &picture.colour {
        Some(Colour::Nclx { primaries, transfer, matrix, full_range }) => println!(
            "colour: nclx {primaries} {transfer} {matrix} {}",
            if *full_range { "full range" } else { "limited range" }
        ),
        Some(Colour::Icc(profile)) => println!("colour: icc {} bytes", profile.len()),
        None => println!("colour: none"),
    }
    println!("grid: {}x{}", picture.rows, picture.columns);
    println!("tiles: {}", picture.tiles.len());
    let first = &picture.tiles[0];
    println!("first tile bytes: {}", first.data.len());
    print_config(first)?;
    write(out, first)
}

fn codec(frame: &KeyFrame) -> &'static str {
    match frame.codec {
        Codec::Hevc => "HEVC",
        Codec::Avc => "AVC",
    }
}

fn print_config(frame: &KeyFrame) -> Result<()> {
    if frame.codec == Codec::Hevc {
        let HevcConfig { bit_depth_luma, chroma_format, .. } = hevc::parse(&frame.decoder_config)?;
        println!("bit depth: {bit_depth_luma}");
        println!("chroma format: {chroma_format}");
    }
    Ok(())
}

fn write(out: Option<&OsString>, frame: &KeyFrame) -> Result<()> {
    if let Some(out) = out {
        std::fs::write(out, &frame.data)?;
    }
    Ok(())
}
