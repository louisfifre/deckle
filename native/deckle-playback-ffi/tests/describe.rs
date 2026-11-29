//! What the two functions of the door answer, through the C types.

mod support;

use std::ffi::{CStr, CString};
use std::path::{Path, PathBuf};

use deckle_playback_ffi::{deckle_playback_describe_file, deckle_playback_free_text};
use support::*;

/// Calls the door as C# does, and gives the text back.
fn describe(path: &Path) -> String {
    let c_path = CString::new(path.to_str().unwrap()).unwrap();
    let answer = deckle_playback_describe_file(c_path.as_ptr());
    assert!(!answer.is_null());
    // SAFETY: the door answered a NUL-terminated text, valid until given back.
    let text = unsafe { CStr::from_ptr(answer) }.to_str().unwrap().to_owned();
    deckle_playback_free_text(answer);
    text
}

fn temp_file(name: &str, bytes: &[u8]) -> PathBuf {
    let dir = std::env::temp_dir().join(format!("deckle-playback-ffi-{}", std::process::id()));
    std::fs::create_dir_all(&dir).unwrap();
    let path = dir.join(name);
    std::fs::write(&path, bytes).unwrap();
    path
}

#[test]
fn fixture_answers_its_three_tracks() {
    let path = Path::new(env!("CARGO_MANIFEST_DIR"))
        .join("../deckle-playback/tests/fixtures/three-tracks.mkv");

    let text = describe(&path);

    assert!(text.starts_with(r#"{"ok":true,"description":{"title":"Playback fixture","duration_seconds":0.25,"#), "{text}");
    assert_eq!(text.matches(r#""number":"#).count(), 3);
    assert!(text.contains(r#""kind":"video","kind_code":1,"codec_id":"V_FFV1""#), "{text}");
    assert!(text.contains(r#""video":{"pixel_width":64,"pixel_height":36}"#), "{text}");
    assert!(text.contains(r#""kind":"audio","kind_code":2,"codec_id":"A_FLAC","name":"Stereo","language":"fre","written_language":"fre""#), "{text}");
    assert!(text.contains(r#""audio":{"channels":2,"written_channels":2,"sampling_frequency":48000,"written_sampling_frequency":48000,"output_sampling_frequency":null,"played_sampling_frequency":48000,"bit_depth":24}"#), "{text}");
    assert!(text.contains(r#""kind":"subtitle","kind_code":17,"codec_id":"S_TEXT/UTF8""#), "{text}");
    assert!(text.contains(r#""language":"eng","written_language":"eng","default":false"#), "{text}");
    assert!(text.contains(r#""forced":true"#), "{text}");
    assert!(text.ends_with("}]}}"), "{text}");
}

#[test]
fn missing_file_answers_io() {
    let path = std::env::temp_dir().join("deckle-playback-ffi-no-such-file.mkv");

    let text = describe(&path);

    assert!(text.starts_with(r#"{"ok":false,"error":{"kind":"io","message":"#), "{text}");
}

#[test]
fn file_that_is_not_matroska_answers_not_matroska() {
    let path = temp_file("not-matroska.bin", b"hello, not a film");

    let text = describe(&path);

    assert!(text.starts_with(r#"{"ok":false,"error":{"kind":"not_matroska","message":"#), "{text}");
}

#[test]
fn null_path_answers_bad_path() {
    let answer = deckle_playback_describe_file(std::ptr::null());
    assert!(!answer.is_null());
    // SAFETY: the door answered a NUL-terminated text, valid until given back.
    let text = unsafe { CStr::from_ptr(answer) }.to_str().unwrap().to_owned();
    deckle_playback_free_text(answer);

    assert!(text.starts_with(r#"{"ok":false,"error":{"kind":"bad_path","message":"#), "{text}");
}

#[test]
fn path_that_is_not_utf8_answers_bad_path() {
    let bytes = [0xFFu8, 0xFE, 0x00];
    let answer = deckle_playback_describe_file(bytes.as_ptr().cast());
    // SAFETY: the door answered a NUL-terminated text, valid until given back.
    let text = unsafe { CStr::from_ptr(answer) }.to_str().unwrap().to_owned();
    deckle_playback_free_text(answer);

    assert!(text.contains(r#""kind":"bad_path""#), "{text}");
}

#[test]
fn freeing_null_is_ignored() {
    deckle_playback_free_text(std::ptr::null_mut());
}

#[test]
fn title_with_quote_backslash_and_newline_comes_out_escaped() {
    let file = matroska_file(&[
        parent(INFO, &[text(TITLE, "He said \"hi\" \\ then\nleft")]),
        parent(TRACKS, &[track(1, 1, "V_FFV1", &[])]),
    ]);
    let path = temp_file("escaped-title.mkv", &file);

    let text = describe(&path);

    assert!(text.starts_with(r#"{"ok":true"#), "{text}");
    assert!(text.contains(r#""title":"He said \"hi\" \\ then\nleft""#), "{text}");
    assert!(!text.contains('\n'));
}

#[test]
fn audio_that_writes_nothing_answers_the_defaults_and_null_written_values() {
    let file = matroska_file(&[parent(TRACKS, &[track(1, 2, "A_FLAC", &[parent(AUDIO, &[])])])]);
    let path = temp_file("bare-audio.mkv", &file);

    let text = describe(&path);

    assert!(text.contains(r#""audio":{"channels":1,"written_channels":null,"sampling_frequency":8000,"written_sampling_frequency":null,"output_sampling_frequency":null,"played_sampling_frequency":8000,"bit_depth":null}"#), "{text}");
}
