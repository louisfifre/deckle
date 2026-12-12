//! The C door to Deckle's playback core.
//!
//! The core forbids unsafe code, because it reads untrusted files. A C door
//! cannot be written without some: it takes a raw pointer and hands one back.
//! So the door lives apart, and holds nothing but that conversion; the reading
//! itself stays in the core.
//!
//! One text crosses the door, in JSON. Nothing else is shared (no struct
//! layout, no allocator, no enum numbering), so there is nothing to keep in
//! step on both sides but the text's shape.
//!
//! The caller owns the text it receives until it gives it back with
//! [`deckle_playback_free_text`]. Freeing it any other way is undefined.

#![deny(unsafe_code)]

mod json;

use std::ffi::{CStr, CString, c_char};
use std::panic::{AssertUnwindSafe, catch_unwind};
use std::path::PathBuf;

use deckle_playback::matroska::{
    AudioSettings, FileDescription, Track, TrackKind, VideoSettings, describe_file,
};
use deckle_playback::Error;

/// Reads the Matroska file at `path` and answers what it declares, as JSON.
///
/// `path` is a NUL-terminated UTF-8 path. The answer is never null and never
/// unwinds; the caller gives it back to [`deckle_playback_free_text`].
#[allow(unsafe_code)]
#[unsafe(no_mangle)]
pub extern "C" fn deckle_playback_describe_file(path: *const c_char) -> *mut c_char {
    let text = catch_unwind(AssertUnwindSafe(|| describe_path(path)))
        .unwrap_or_else(|_| error_json("panic", "the reader failed unexpectedly"));
    // The JSON writer escapes every control character, NUL included, so the
    // conversion cannot fail; the fallback keeps the door total anyway.
    let text = CString::new(text).unwrap_or_default();
    text.into_raw()
}

/// Takes back a text answered by [`deckle_playback_describe_file`]. Null is
/// ignored.
#[allow(unsafe_code)]
#[unsafe(no_mangle)]
pub extern "C" fn deckle_playback_free_text(text: *mut c_char) {
    if text.is_null() {
        return;
    }
    // SAFETY: the caller promises `text` came from `deckle_playback_describe_file`,
    // which made it with `CString::into_raw`, and gives it back only once.
    drop(unsafe { CString::from_raw(text) });
}

fn describe_path(path: *const c_char) -> String {
    let Some(path) = read_path(path) else {
        return error_json("bad_path", "the path is null or is not valid UTF-8");
    };
    match describe_file(&path) {
        Ok(description) => success_json(&description),
        Err(error) => error_json(error_kind(&error), &error.to_string()),
    }
}

#[allow(unsafe_code)]
fn read_path(path: *const c_char) -> Option<PathBuf> {
    if path.is_null() {
        return None;
    }
    // SAFETY: `path` is not null, and the caller promises it points to a
    // NUL-terminated string that stays valid for the duration of the call.
    let bytes = unsafe { CStr::from_ptr(path) };
    bytes.to_str().ok().map(PathBuf::from)
}

fn error_kind(error: &Error) -> &'static str {
    match error {
        Error::Io(_) => "io",
        Error::NotMatroska { .. } => "not_matroska",
        Error::Malformed { .. } => "malformed",
        Error::TracksNotFound => "tracks_not_found",
        Error::NotHeif { .. } => "not_heif",
        Error::Unsupported { .. } => "unsupported",
        Error::Decode { .. } => "decode",
    }
}

fn error_json(kind: &str, message: &str) -> String {
    format!(
        r#"{{"ok":false,"error":{{"kind":{},"message":{}}}}}"#,
        json::string(kind),
        json::string(message)
    )
}

fn success_json(description: &FileDescription) -> String {
    let tracks: Vec<String> = description.tracks.iter().map(track_json).collect();
    format!(
        r#"{{"ok":true,"description":{{"title":{},"duration_seconds":{},"muxing_app":{},"writing_app":{},"tracks":[{}]}}}}"#,
        json::option(description.title.as_deref(), json::string),
        json::option(description.duration_seconds, json::float),
        json::option(description.muxing_app.as_deref(), json::string),
        json::option(description.writing_app.as_deref(), json::string),
        tracks.join(",")
    )
}

fn track_json(track: &Track) -> String {
    let (kind, kind_code) = match track.kind {
        TrackKind::Video => ("video", 1),
        TrackKind::Audio => ("audio", 2),
        TrackKind::Subtitle => ("subtitle", 17),
        TrackKind::Other(number) => ("other", number),
    };
    format!(
        r#"{{"number":{},"kind":{},"kind_code":{},"codec_id":{},"name":{},"language":{},"written_language":{},"default":{},"written_default":{},"forced":{},"written_forced":{},"video":{},"audio":{}}}"#,
        track.number,
        json::string(kind),
        kind_code,
        json::string(&track.codec_id),
        json::option(track.name.as_deref(), json::string),
        json::string(track.language()),
        json::option(track.written_language.as_deref(), json::string),
        track.is_default(),
        json::option(track.written_default, |v| v.to_string()),
        track.is_forced(),
        json::option(track.written_forced, |v| v.to_string()),
        json::option(track.video, video_json),
        json::option(track.audio, audio_json),
    )
}

fn video_json(video: VideoSettings) -> String {
    format!(
        r#"{{"pixel_width":{},"pixel_height":{}}}"#,
        video.pixel_width, video.pixel_height
    )
}

fn audio_json(audio: AudioSettings) -> String {
    format!(
        r#"{{"channels":{},"written_channels":{},"sampling_frequency":{},"written_sampling_frequency":{},"output_sampling_frequency":{},"played_sampling_frequency":{},"bit_depth":{}}}"#,
        audio.channels(),
        json::option(audio.written_channels, |v| v.to_string()),
        json::float(audio.sampling_frequency()),
        json::option(audio.written_sampling_frequency, json::float),
        json::option(audio.output_sampling_frequency, json::float),
        json::float(audio.played_sampling_frequency()),
        json::option(audio.bit_depth, |v| v.to_string()),
    )
}
