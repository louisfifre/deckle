//! What `matroska::first_key_frame` answers for a film.

mod support;

use std::io::Cursor;

use deckle_playback::hevc;
use deckle_playback::matroska::{first_key_frame, first_key_frame_file};
use deckle_playback::{Codec, Error};
use support::*;

const CONFIG: [u8; 23] = [1; 23];

fn video_track(codec_id: &str, more: &[Vec<u8>]) -> Vec<u8> {
    let mut children = vec![element(CODEC_PRIVATE, &CONFIG)];
    children.extend_from_slice(more);
    track(1, 1, codec_id, &children)
}

fn hevc_tracks() -> Vec<u8> {
    parent(TRACKS, &[video_track("V_MPEGH/ISO/HEVC", &[])])
}

#[test]
fn blocks_that_are_not_the_key_frame_of_the_video_are_skipped() {
    let cluster = parent(
        CLUSTER,
        &[
            unsigned(CLUSTER_TIMESTAMP, 0),
            element(SIMPLE_BLOCK, &block_content(1, 0, 0x00, &[1, 1])),
            element(SIMPLE_BLOCK, &block_content(2, 0, 0x80, &[2, 2])),
            element(SIMPLE_BLOCK, &block_content(1, 40, 0x80, &[3, 3, 3])),
        ],
    );
    let file = matroska_file(&[hevc_tracks(), cluster]);

    let found = first_key_frame(Cursor::new(file)).unwrap();

    assert_eq!(found.track_number, 1);
    assert_eq!(found.timestamp_ns, 40_000_000);
    assert_eq!(found.frame.codec, Codec::Hevc);
    assert_eq!(found.frame.decoder_config, CONFIG);
    assert_eq!(found.frame.data, [3, 3, 3]);
}

#[test]
fn block_in_a_group_without_reference_is_a_key_frame() {
    let referring = parent(
        BLOCK_GROUP,
        &[
            element(BLOCK, &block_content(1, 0, 0x00, &[1])),
            element(REFERENCE_BLOCK, &[0x7F]),
        ],
    );
    let alone = parent(BLOCK_GROUP, &[element(BLOCK, &block_content(1, 0, 0x00, &[2]))]);
    let cluster = parent(CLUSTER, &[unsigned(CLUSTER_TIMESTAMP, 0), referring, alone]);
    let file = matroska_file(&[hevc_tracks(), cluster]);

    let found = first_key_frame(Cursor::new(file)).unwrap();

    assert_eq!(found.frame.data, [2]);
}

#[test]
fn timestamp_adds_the_cluster_and_the_block_and_applies_the_scale() {
    let cluster = parent(
        CLUSTER,
        &[
            unsigned(CLUSTER_TIMESTAMP, 10),
            element(SIMPLE_BLOCK, &block_content(1, -3, 0x80, &[1])),
        ],
    );
    let file = matroska_file(&[
        parent(INFO, &[unsigned(TIMESTAMP_SCALE, 500_000)]),
        hevc_tracks(),
        cluster,
    ]);

    let found = first_key_frame(Cursor::new(file)).unwrap();

    assert_eq!(found.timestamp_ns, 3_500_000);
}

#[test]
fn video_that_is_neither_hevc_nor_avc_is_unsupported() {
    let file = matroska_file(&[parent(TRACKS, &[video_track("V_VP9", &[])])]);

    assert!(matches!(first_key_frame(Cursor::new(file)), Err(Error::Unsupported { .. })));
}

/// A track whose frames went through one compression of the given algorithm.
fn compressed(algorithm: u64, settings: &[u8]) -> Vec<u8> {
    parent(
        CONTENT_ENCODINGS,
        &[parent(
            CONTENT_ENCODING,
            &[parent(
                CONTENT_COMPRESSION,
                &[unsigned(CONTENT_COMP_ALGO, algorithm), element(CONTENT_COMP_SETTINGS, settings)],
            )],
        )],
    )
}

#[test]
fn video_compressed_with_zlib_is_unsupported() {
    let file = matroska_file(&[parent(
        TRACKS,
        &[video_track("V_MPEGH/ISO/HEVC", &[compressed(0, &[])])],
    )]);

    assert!(matches!(first_key_frame(Cursor::new(file)), Err(Error::Unsupported { .. })));
}

/// A film found on the maintainer's drive stores each frame without its
/// first byte, a zero, written once in the track: the frame is whole again
/// with that byte in front.
#[test]
fn stripped_header_is_put_back_in_front_of_the_frame() {
    let tracks = parent(TRACKS, &[video_track("V_MPEG4/ISO/AVC", &[compressed(3, &[0x00])])]);
    let cluster = parent(
        CLUSTER,
        &[unsigned(CLUSTER_TIMESTAMP, 0), element(SIMPLE_BLOCK, &block_content(1, 0, 0x80, &[0, 0, 5]))],
    );
    let file = matroska_file(&[tracks, cluster]);

    let found = first_key_frame(Cursor::new(file)).unwrap();

    assert_eq!(found.frame.data, [0, 0, 0, 5]);
}

/// Films FFmpeg wrote, each beside the first frame FFmpeg itself takes out of
/// it.
///
/// Made with FFmpeg 9.0.2:
///
/// ```text
/// ffmpeg -f lavfi -i "testsrc=d=0.5:s=64x64:r=24" -c:v libx265 -pix_fmt yuv420p10le
///   -x265-params log-level=error -fflags +bitexact -flags:v +bitexact hevc-10bit.mkv
/// ffmpeg -f lavfi -i "testsrc=d=0.5:s=64x64:r=24" -c:v libx264 -pix_fmt yuv420p
///   -fflags +bitexact -flags:v +bitexact avc.mkv
/// ffmpeg -i X.mkv -map 0:v:0 -c copy -frames:v 1 -f data X.key-frame.bin
/// ```
///
/// `ffprobe -select_streams v:0 -read_intervals "%+#1" -show_entries
/// packet=pts_time,size,flags,data_hash -show_data_hash SHA256` printed, for
/// the HEVC film, `pts_time=0.000000|size=642|flags=K__` and the SHA-256 of
/// `hevc-10bit.key-frame.bin`; for the AVC film, `pts_time=0.000000|size=1459|
/// flags=K__` and the SHA-256 of `avc.key-frame.bin`. So each `.key-frame.bin`
/// is exactly the first packet ffprobe sees, a key frame at time zero. The
/// HEVC film's `pix_fmt` is `yuv420p10le`: 10 bits, colour sampled 4:2:0.
fn fixture(name: &str) -> std::path::PathBuf {
    std::path::Path::new(env!("CARGO_MANIFEST_DIR")).join("tests/fixtures").join(name)
}

#[test]
fn hevc_film_written_by_ffmpeg_gives_the_frame_ffmpeg_takes_out() {
    let found = first_key_frame_file(&fixture("hevc-10bit.mkv")).unwrap();

    assert_eq!(found.track_number, 1);
    assert_eq!(found.timestamp_ns, 0);
    assert_eq!(found.frame.codec, Codec::Hevc);
    assert_eq!(found.frame.data, std::fs::read(fixture("hevc-10bit.key-frame.bin")).unwrap());
    let config = hevc::parse(&found.frame.decoder_config).unwrap();
    assert_eq!((config.bit_depth_luma, config.bit_depth_chroma), (10, 10));
    assert_eq!(config.chroma_format, 1);
}

#[test]
fn avc_film_written_by_ffmpeg_gives_the_frame_ffmpeg_takes_out() {
    let found = first_key_frame_file(&fixture("avc.mkv")).unwrap();

    assert_eq!(found.track_number, 1);
    assert_eq!(found.timestamp_ns, 0);
    assert_eq!(found.frame.codec, Codec::Avc);
    assert_eq!(found.frame.data, std::fs::read(fixture("avc.key-frame.bin")).unwrap());
}
