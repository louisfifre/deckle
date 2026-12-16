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
