//! Prints what a Matroska file declares about itself.
//!
//!     describe [--tsv] <file.mkv>
//!
//! A value the file did not write, and that the format fills in, is shown
//! with a star: it is what a player applies, not what the file says.
//!
//! `--tsv` prints one line per track with tabs between the fields, for a
//! script that compares this reading with another tool's.

use std::env;
use std::path::Path;
use std::process::ExitCode;

use deckle_playback::matroska::{FileDescription, Track, TrackKind, describe_file};

fn main() -> ExitCode {
    let mut arguments: Vec<_> = env::args_os().skip(1).collect();
    let tab_separated = arguments.first().is_some_and(|argument| argument == "--tsv");
    if tab_separated {
        arguments.remove(0);
    }
    let [path] = arguments.as_slice() else {
        eprintln!("usage: describe [--tsv] <file.mkv>");
        return ExitCode::from(2);
    };

    match describe_file(Path::new(path)) {
        Ok(description) if tab_separated => {
            print_tab_separated(&description);
            ExitCode::SUCCESS
        }
        Ok(description) => {
            print_description(&description);
            ExitCode::SUCCESS
        }
        Err(error) => {
            eprintln!("{error}");
            ExitCode::FAILURE
        }
    }
}

fn print_description(description: &FileDescription) {
    println!("Title     {}", description.title.as_deref().unwrap_or("(none)"));
    println!("Duration  {}", description.duration_seconds.map_or("(none)".into(), clock));
    println!("Made by   {}", description.writing_app.as_deref().unwrap_or("(unknown)"));
    println!("Laid out  {}", description.muxing_app.as_deref().unwrap_or("(unknown)"));
    println!();

    let rows: Vec<[String; 7]> = description.tracks.iter().map(row).collect();
    let titles = ["#", "Kind", "Format", "Language", "Default", "Forced", "Details"];
    let widths: Vec<usize> = (0..titles.len())
        .map(|column| {
            rows.iter()
                .map(|row| row[column].chars().count())
                .chain([titles[column].len()])
                .max()
                .unwrap_or(0)
        })
        .collect();

    print_row(&titles.map(String::from), &widths);
    for row in &rows {
        print_row(row, &widths);
    }

    println!();
    println!("* not written in the file: the value the format gives by default");
}

/// One line per track: number, kind, format, language, default, forced,
/// whether each of the last three was written (1) or filled in (0), then
/// channels, sampling frequency, bit depth, width and height, empty when the
/// track has none.
fn print_tab_separated(description: &FileDescription) {
    for track in &description.tracks {
        let number = |value: Option<u64>| value.map(|value| value.to_string()).unwrap_or_default();
        let fields = [
            track.number.to_string(),
            kind(track.kind),
            track.codec_id.clone(),
            track.language().to_string(),
            u8::from(track.is_default()).to_string(),
            u8::from(track.is_forced()).to_string(),
            u8::from(track.written_language.is_some()).to_string(),
            u8::from(track.written_default.is_some()).to_string(),
            u8::from(track.written_forced.is_some()).to_string(),
            number(track.audio.map(|audio| audio.channels())),
            track.audio.map(|audio| audio.played_sampling_frequency().to_string()).unwrap_or_default(),
            number(track.audio.and_then(|audio| audio.bit_depth)),
            number(track.video.map(|video| video.pixel_width)),
            number(track.video.map(|video| video.pixel_height)),
        ];
        println!("{}", fields.join("\t"));
    }
}

fn row(track: &Track) -> [String; 7] {
    [
        track.number.to_string(),
        kind(track.kind),
        track.codec_id.clone(),
        starred(track.language(), track.written_language.is_none()),
        starred(yes_no(track.is_default()), track.written_default.is_none()),
        starred(yes_no(track.is_forced()), track.written_forced.is_none()),
        details(track),
    ]
}

fn kind(kind: TrackKind) -> String {
    match kind {
        TrackKind::Video => "video".into(),
        TrackKind::Audio => "audio".into(),
        TrackKind::Subtitle => "subtitle".into(),
        TrackKind::Other(number) => format!("other ({number})"),
    }
}

fn details(track: &Track) -> String {
    let mut parts = Vec::new();
    if let Some(video) = track.video {
        parts.push(format!("{}x{}", video.pixel_width, video.pixel_height));
    }
    if let Some(audio) = track.audio {
        parts.push(starred(
            &format!("{} ch", audio.channels()),
            audio.written_channels.is_none(),
        ));
        // The output frequency, when written, decides the played one: the
        // value is filled in only when the file wrote neither.
        parts.push(starred(
            &format!("{} Hz", audio.played_sampling_frequency()),
            audio.output_sampling_frequency.is_none() && audio.written_sampling_frequency.is_none(),
        ));
        if let Some(bit_depth) = audio.bit_depth {
            parts.push(format!("{bit_depth} bit"));
        }
    }
    if let Some(name) = &track.name {
        parts.push(format!("\"{name}\""));
    }
    parts.join(", ")
}

fn starred(value: &str, filled_in: bool) -> String {
    if filled_in { format!("{value} *") } else { value.to_string() }
}

fn yes_no(value: bool) -> &'static str {
    if value { "yes" } else { "no" }
}

fn clock(seconds: f64) -> String {
    let whole = seconds as u64;
    let milliseconds = ((seconds - whole as f64) * 1000.0).round() as u64;
    format!("{}:{:02}:{:02}.{:03}", whole / 3600, whole / 60 % 60, whole % 60, milliseconds.min(999))
}

fn print_row(cells: &[String; 7], widths: &[usize]) {
    let line: Vec<String> = cells
        .iter()
        .zip(widths)
        .map(|(cell, &width)| format!("{cell:<width$}"))
        .collect();
    println!("{}", line.join("  ").trim_end());
}
