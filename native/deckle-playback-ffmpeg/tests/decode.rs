//! Each test decodes a key frame two ways and asks for the same picture, byte
//! for byte: through our reading of the file and `decode`, and through ffmpeg
//! reading the whole file itself. The files are the playback core's fixtures,
//! made by FFmpeg 9.0.2 from a 64 × 64 test pattern (see its tests).
//!
//! These tests need the ffmpeg program on PATH. Without it they fail, they
//! are never skipped.

use std::path::{Path, PathBuf};

use deckle_playback::{Chroma, Picture, PixelFormat, heif, matroska};
use deckle_playback_ffmpeg::{decode, run_ffmpeg, y4m};

fn fixture(name: &str) -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR")).join("../deckle-playback/tests/fixtures").join(name)
}

/// The first picture ffmpeg decodes from a whole file, reading it itself.
fn ffmpeg_reads(path: &Path) -> Picture {
    y4m::read(&run_ffmpeg(&["-i", path.to_str().unwrap()], &[]).unwrap()).unwrap()
}

#[test]
fn decodes_the_key_frame_of_an_hevc_film_in_ten_bits() {
    let path = fixture("hevc-10bit.mkv");
    let picture = decode(&matroska::first_key_frame_file(&path).unwrap().frame).unwrap();
    assert_eq!((picture.width, picture.height), (64, 64));
    assert_eq!(picture.format, PixelFormat { chroma: Chroma::Yuv420, bit_depth: 10 });
    assert_eq!(picture, ffmpeg_reads(&path));
}

#[test]
fn decodes_the_key_frame_of_an_avc_film() {
    let path = fixture("avc.mkv");
    let picture = decode(&matroska::first_key_frame_file(&path).unwrap().frame).unwrap();
    assert_eq!((picture.width, picture.height), (64, 64));
    assert_eq!(picture.format, PixelFormat { chroma: Chroma::Yuv420, bit_depth: 8 });
    assert_eq!(picture, ffmpeg_reads(&path));
}

/// No tool of the machine writes an HEIC, and no HEIC with a licence that
/// allows a copy was found. The test therefore wraps the HEVC film's key
/// frame into the smallest HEIC that HEIF allows, a single picture, writes it
/// to a file, and lets ffmpeg's own HEIF reader decode that file.
#[test]
fn decodes_the_picture_of_an_heic_photo() {
    let frame = matroska::first_key_frame_file(&fixture("hevc-10bit.mkv")).unwrap().frame;
    let path = std::env::temp_dir().join(format!("deckle-playback-ffmpeg-{}.heic", std::process::id()));
    std::fs::write(&path, heic(&frame.decoder_config, &frame.data, 64, 64)).unwrap();

    let photo = heif::primary_picture_file(&path).unwrap();
    let picture = decode(&photo.tiles[0]).unwrap();
    let reference = ffmpeg_reads(&path);
    std::fs::remove_file(&path).unwrap();
    assert_eq!((picture.width, picture.height), (photo.width, photo.height));
    assert_eq!(picture, reference);
}

#[test]
fn a_damaged_key_frame_is_a_decode_error() {
    let mut frame = matroska::first_key_frame_file(&fixture("avc.mkv")).unwrap().frame;
    frame.data = vec![0, 0, 0, 3, 0xFF, 0xFF, 0xFF];
    let error = decode(&frame).unwrap_err();
    assert!(matches!(error, deckle_playback::Error::Decode { .. }), "{error}");
}

/// An HEIC of one HEVC picture: the file type, then `meta` (handler, primary
/// item, item list, item location, item properties), then `mdat` with the
/// picture's bytes.
fn heic(hvcc: &[u8], data: &[u8], width: u32, height: u32) -> Vec<u8> {
    let ftyp = boxed(b"ftyp", &[b"heic", &[0; 4][..], b"mif1", b"heic"].concat());
    let hdlr = full_box(b"hdlr", &[&[0; 4][..], b"pict", &[0; 13]].concat());
    let pitm = full_box(b"pitm", &1u16.to_be_bytes());
    let infe = [&[2, 0, 0, 0][..], &1u16.to_be_bytes(), &[0, 0], b"hvc1", &[0]].concat();
    let iinf = full_box(b"iinf", &[&1u16.to_be_bytes()[..], &boxed(b"infe", &infe)].concat());
    let ispe = full_box(b"ispe", &[width.to_be_bytes(), height.to_be_bytes()].concat());
    let ipco = boxed(b"ipco", &[boxed(b"hvcC", hvcc), ispe].concat());
    // Item 1 has property 1 (hvcC, marked essential) and property 2 (ispe).
    let ipma = full_box(b"ipma", &[&1u32.to_be_bytes()[..], &1u16.to_be_bytes(), &[2, 0x81, 0x02]].concat());
    let iprp = boxed(b"iprp", &[ipco, ipma].concat());
    let iloc = |offset: u32| {
        // Offsets and lengths on 4 bytes, no base offset, item 1 in one extent.
        let entry = [&1u16.to_be_bytes()[..], &[0, 0], &1u16.to_be_bytes(), &offset.to_be_bytes(), &(data.len() as u32).to_be_bytes()];
        full_box(b"iloc", &[&[0x44, 0x00][..], &1u16.to_be_bytes(), &entry.concat()].concat())
    };
    let meta = |offset| full_box(b"meta", &[hdlr.clone(), pitm.clone(), iinf.clone(), iloc(offset), iprp.clone()].concat());
    let offset = (ftyp.len() + meta(0).len() + 8) as u32;
    [ftyp, meta(offset), boxed(b"mdat", data)].concat()
}

fn boxed(kind: &[u8; 4], content: &[u8]) -> Vec<u8> {
    [&((content.len() + 8) as u32).to_be_bytes()[..], kind, content].concat()
}

fn full_box(kind: &[u8; 4], content: &[u8]) -> Vec<u8> {
    boxed(kind, &[&[0, 0, 0, 0][..], content].concat())
}
