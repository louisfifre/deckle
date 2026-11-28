//! What `matroska::describe` answers for a file, good or damaged.

mod support;

use std::io::Cursor;
use std::path::Path;

use deckle_playback::Error;
use deckle_playback::matroska::{TrackKind, describe, describe_file};
use support::*;

#[test]
fn describes_each_track_as_the_file_declares_it() {
    let file = matroska_file(&[
        parent(INFO, &[text(TITLE, "A film")]),
        parent(
            TRACKS,
            &[
                track(
                    1,
                    1,
                    "V_MPEGH/ISO/HEVC",
                    &[parent(VIDEO, &[unsigned(PIXEL_WIDTH, 3840), unsigned(PIXEL_HEIGHT, 2160)])],
                ),
                track(
                    2,
                    2,
                    "A_DTS",
                    &[
                        text(NAME, "Original"),
                        text(LANGUAGE, "jpn"),
                        unsigned(FLAG_DEFAULT, 1),
                        parent(
                            AUDIO,
                            &[
                                float(SAMPLING_FREQUENCY, 48000.0),
                                unsigned(CHANNELS, 6),
                                unsigned(BIT_DEPTH, 24),
                            ],
                        ),
                    ],
                ),
                track(
                    3,
                    17,
                    "S_HDMV/PGS",
                    &[text(LANGUAGE, "fre"), unsigned(FLAG_DEFAULT, 0), unsigned(FLAG_FORCED, 1)],
                ),
            ],
        ),
    ]);

    let description = describe(Cursor::new(file)).unwrap();

    assert_eq!(description.title.as_deref(), Some("A film"));
    assert_eq!(description.tracks.len(), 3);

    let video = &description.tracks[0];
    assert_eq!(video.kind, TrackKind::Video);
    assert_eq!(video.codec_id, "V_MPEGH/ISO/HEVC");
    let image = video.video.unwrap();
    assert_eq!((image.pixel_width, image.pixel_height), (3840, 2160));

    let audio = &description.tracks[1];
    assert_eq!(audio.kind, TrackKind::Audio);
    assert_eq!(audio.name.as_deref(), Some("Original"));
    assert_eq!(audio.language(), "jpn");
    assert!(audio.is_default());
    let sound = audio.audio.unwrap();
    assert_eq!(sound.sampling_frequency(), 48000.0);
    assert_eq!(sound.channels(), 6);
    assert_eq!(sound.bit_depth, Some(24));

    let subtitle = &description.tracks[2];
    assert_eq!(subtitle.kind, TrackKind::Subtitle);
    assert_eq!(subtitle.language(), "fre");
    assert!(!subtitle.is_default());
    assert!(subtitle.is_forced());
}

#[test]
fn value_the_file_left_out_is_filled_in_and_stays_marked_as_not_written() {
    let file = matroska_file(&[parent(TRACKS, &[track(1, 2, "A_FLAC", &[])])]);

    let description = describe(Cursor::new(file)).unwrap();
    let track = &description.tracks[0];

    assert_eq!(track.written_language, None);
    assert_eq!(track.language(), "eng");
    assert_eq!(track.written_default, None);
    assert!(track.is_default());
    assert_eq!(track.written_forced, None);
    assert!(!track.is_forced());
}

#[test]
fn audio_that_writes_neither_channels_nor_frequency_is_filled_in_and_marked() {
    let file = matroska_file(&[parent(TRACKS, &[track(1, 2, "A_FLAC", &[parent(AUDIO, &[])])])]);

    let description = describe(Cursor::new(file)).unwrap();
    let sound = description.tracks[0].audio.unwrap();

    assert_eq!(sound.written_channels, None);
    assert_eq!(sound.channels(), 1);
    assert_eq!(sound.written_sampling_frequency, None);
    assert_eq!(sound.sampling_frequency(), 8000.0);
    assert_eq!(sound.played_sampling_frequency(), 8000.0);
}

#[test]
fn audio_that_writes_channels_and_frequency_answers_them_as_written() {
    let sound = parent(AUDIO, &[float(SAMPLING_FREQUENCY, 44100.0), unsigned(CHANNELS, 2)]);
    let file = matroska_file(&[parent(TRACKS, &[track(1, 2, "A_FLAC", &[sound])])]);

    let description = describe(Cursor::new(file)).unwrap();
    let sound = description.tracks[0].audio.unwrap();

    assert_eq!(sound.written_channels, Some(2));
    assert_eq!(sound.channels(), 2);
    assert_eq!(sound.written_sampling_frequency, Some(44100.0));
    assert_eq!(sound.sampling_frequency(), 44100.0);
}

#[test]
fn current_language_form_wins_over_the_old_one() {
    let file = matroska_file(&[parent(
        TRACKS,
        &[track(1, 2, "A_FLAC", &[text(LANGUAGE, "fre"), text(LANGUAGE_BCP47, "fr-CA")])],
    )]);

    let description = describe(Cursor::new(file)).unwrap();

    assert_eq!(description.tracks[0].language(), "fr-CA");
}

#[test]
fn track_that_plays_faster_than_it_stores_answers_the_played_frequency() {
    // HE-AAC as a film on disk writes it: 24 kHz stored, 48 kHz played.
    let sound = parent(
        AUDIO,
        &[float(SAMPLING_FREQUENCY, 24000.0), float(OUTPUT_SAMPLING_FREQUENCY, 48000.0)],
    );
    let file = matroska_file(&[parent(TRACKS, &[track(1, 2, "A_AAC", &[sound])])]);

    let description = describe(Cursor::new(file)).unwrap();
    let sound = description.tracks[0].audio.unwrap();

    assert_eq!(sound.sampling_frequency(), 24000.0);
    assert_eq!(sound.played_sampling_frequency(), 48000.0);
}

#[test]
fn track_that_plays_as_it_stores_answers_the_stored_frequency() {
    let sound = parent(AUDIO, &[float(SAMPLING_FREQUENCY, 44100.0)]);
    let file = matroska_file(&[parent(TRACKS, &[track(1, 2, "A_FLAC", &[sound])])]);

    let description = describe(Cursor::new(file)).unwrap();

    assert_eq!(description.tracks[0].audio.unwrap().played_sampling_frequency(), 44100.0);
}

#[test]
fn duration_is_counted_in_the_unit_the_file_names() {
    // 90 units of one tenth of a second, the scale written after the duration.
    let file = matroska_file(&[
        parent(INFO, &[float(DURATION, 90.0), unsigned(TIMESTAMP_SCALE, 100_000_000)]),
        parent(TRACKS, &[track(1, 2, "A_FLAC", &[])]),
    ]);

    let description = describe(Cursor::new(file)).unwrap();

    assert_eq!(description.duration_seconds, Some(9.0));
}

#[test]
fn duration_is_counted_in_milliseconds_when_the_file_names_no_unit() {
    let file = matroska_file(&[
        parent(INFO, &[float(DURATION, 1500.0)]),
        parent(TRACKS, &[track(1, 2, "A_FLAC", &[])]),
    ]);

    let description = describe(Cursor::new(file)).unwrap();

    assert_eq!(description.duration_seconds, Some(1.5));
}

#[test]
fn element_it_does_not_know_is_stepped_over() {
    let file = matroska_file(&[
        element(VOID, &[0; 32]),
        parent(TRACKS, &[element(VOID, &[0; 8]), track(1, 2, "A_FLAC", &[element(VOID, &[0; 4])])]),
    ]);

    let description = describe(Cursor::new(file)).unwrap();

    assert_eq!(description.tracks.len(), 1);
}

#[test]
fn media_is_never_read() {
    // The Cluster holds bytes that are not elements: reading into it fails.
    let file = matroska_file(&[
        parent(TRACKS, &[track(1, 2, "A_FLAC", &[])]),
        element(CLUSTER, &[0x00; 64]),
    ]);

    let description = describe(Cursor::new(file)).unwrap();

    assert_eq!(description.tracks.len(), 1);
}

#[test]
fn segment_of_unknown_size_runs_to_the_end_of_the_file() {
    let tracks = parent(TRACKS, &[track(1, 2, "A_FLAC", &[])]);
    let file = [header("matroska"), SEGMENT.to_vec(), UNKNOWN_SIZE.to_vec(), tracks].concat();

    let description = describe(Cursor::new(file)).unwrap();

    assert_eq!(description.tracks.len(), 1);
}

#[test]
fn webm_reads_as_matroska() {
    let tracks = parent(TRACKS, &[track(1, 2, "A_OPUS", &[])]);
    let file = [header("webm"), parent(SEGMENT, &[tracks])].concat();

    assert!(describe(Cursor::new(file)).is_ok());
}

#[test]
fn file_of_another_kind_is_refused_as_not_matroska() {
    let riff = b"RIFF\x24\x00\x00\x00WAVEfmt ".to_vec();
    assert!(matches!(describe(Cursor::new(riff)), Err(Error::NotMatroska { found: None })));

    let empty = Vec::new();
    assert!(matches!(describe(Cursor::new(empty)), Err(Error::NotMatroska { found: None })));
}

#[test]
fn ebml_file_of_another_type_is_refused_with_the_type_it_names() {
    let file = [header("other"), parent(SEGMENT, &[])].concat();

    match describe(Cursor::new(file)) {
        Err(Error::NotMatroska { found }) => assert_eq!(found.as_deref(), Some("other")),
        other => panic!("expected a refusal, got {other:?}"),
    }
}

#[test]
fn file_cut_short_is_reported_as_damaged() {
    let mut file = matroska_file(&[parent(TRACKS, &[track(1, 2, "A_FLAC", &[])])]);
    file.truncate(file.len() - 3);

    assert!(matches!(describe(Cursor::new(file)), Err(Error::Malformed { .. })));
}

#[test]
fn element_longer_than_its_parent_is_reported_as_damaged() {
    // A track whose codec name claims more bytes than the track holds.
    let mut entry = unsigned(TRACK_NUMBER, 1);
    entry.extend_from_slice(CODEC_ID);
    entry.push(0x90); // a size of 16, with only 2 bytes behind it
    entry.extend_from_slice(b"A_");
    let file = matroska_file(&[parent(TRACKS, &[element(TRACK_ENTRY, &entry)])]);

    assert!(matches!(describe(Cursor::new(file)), Err(Error::Malformed { .. })));
}

#[test]
fn track_without_a_format_is_reported_as_damaged() {
    let entry = parent(TRACK_ENTRY, &[unsigned(TRACK_NUMBER, 1), unsigned(TRACK_TYPE, 2)]);
    let file = matroska_file(&[parent(TRACKS, &[entry])]);

    assert!(matches!(describe(Cursor::new(file)), Err(Error::Malformed { .. })));
}

#[test]
fn file_without_a_track_list_before_its_media_is_reported() {
    let file = matroska_file(&[parent(INFO, &[]), element(CLUSTER, &[0x00; 16])]);

    assert!(matches!(describe(Cursor::new(file)), Err(Error::TracksNotFound)));
}

/// A file FFmpeg wrote, read the way ffprobe reads it.
///
/// Made with FFmpeg 9.0.2:
///
/// ```text
/// ffmpeg -f lavfi -i "testsrc=d=0.25:s=64x36:r=24" -f lavfi -i "sine=f=440:d=0.25:r=48000" -i line.srt
///   -map 0:v -map 1:a -map 2:s -c:v ffv1 -c:a flac -sample_fmt s32 -ac 2 -c:s srt
///   -metadata title="Playback fixture" -metadata:s:a:0 language=fre -metadata:s:a:0 title="Stereo"
///   -metadata:s:s:0 language=eng -disposition:v:0 default -disposition:a:0 default -disposition:s:0 forced
///   -fflags +bitexact -flags:v +bitexact -flags:a +bitexact three-tracks.mkv
/// ```
///
/// The expected values are the ones `ffprobe -show_streams -show_format`
/// printed for that file.
#[test]
fn file_written_by_ffmpeg_reads_as_ffprobe_reads_it() {
    let path = Path::new(env!("CARGO_MANIFEST_DIR")).join("tests/fixtures/three-tracks.mkv");

    let description = describe_file(&path).unwrap();

    assert_eq!(description.title.as_deref(), Some("Playback fixture"));
    assert_eq!(description.duration_seconds, Some(0.25));
    assert_eq!(description.tracks.len(), 3);

    let video = &description.tracks[0];
    assert_eq!(video.kind, TrackKind::Video);
    assert_eq!(video.codec_id, "V_FFV1");
    let image = video.video.unwrap();
    assert_eq!((image.pixel_width, image.pixel_height), (64, 36));
    assert!(video.is_default());
    assert!(!video.is_forced());

    let audio = &description.tracks[1];
    assert_eq!(audio.kind, TrackKind::Audio);
    assert_eq!(audio.codec_id, "A_FLAC");
    assert_eq!(audio.language(), "fre");
    assert_eq!(audio.name.as_deref(), Some("Stereo"));
    let sound = audio.audio.unwrap();
    assert_eq!(sound.sampling_frequency(), 48000.0);
    assert_eq!(sound.channels(), 2);
    assert_eq!(sound.bit_depth, Some(24));
    assert!(audio.is_default());

    let subtitle = &description.tracks[2];
    assert_eq!(subtitle.kind, TrackKind::Subtitle);
    assert_eq!(subtitle.codec_id, "S_TEXT/UTF8");
    assert_eq!(subtitle.language(), "eng");
    assert!(!subtitle.is_default());
    assert!(subtitle.is_forced());
}
