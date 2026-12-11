#![forbid(unsafe_code)]

pub mod annex_b;
pub mod y4m;

use std::io::{self, Read, Write};
use std::process::{Command, Stdio};
use std::thread;

use deckle_playback::{Codec, Error, KeyFrame, Picture, Result};

pub fn decode(key_frame: &KeyFrame) -> Result<Picture> {
    let stream = annex_b::annex_b(key_frame)?;
    let demuxer = match key_frame.codec {
        Codec::Hevc => "hevc",
        Codec::Avc => "h264",
    };
    let output = run_ffmpeg(&["-f", demuxer, "-i", "pipe:0"], &stream)?;
    y4m::read(&output)
}

pub fn run_ffmpeg(input: &[&str], stdin: &[u8]) -> Result<Vec<u8>> {
    let mut child = Command::new("ffmpeg")
        .args(["-hide_banner", "-loglevel", "error", "-nostdin"])
        .args(input)
        .args(["-frames:v", "1", "-f", "yuv4mpegpipe", "-strict", "-1", "pipe:1"])
        .stdin(Stdio::piped())
        .stdout(Stdio::piped())
        .stderr(Stdio::piped())
        .spawn()
        .map_err(|error| io::Error::new(error.kind(), format!("ffmpeg could not be started: {error}")))?;

    let mut input_pipe = child.stdin.take().expect("stdin is piped");
    let mut output_pipe = child.stdout.take().expect("stdout is piped");
    let mut errors_pipe = child.stderr.take().expect("stderr is piped");
    let (output, errors) = thread::scope(|scope| {
        scope.spawn(move || {
            let _ = input_pipe.write_all(stdin);
        });
        let errors = scope.spawn(move || {
            let mut errors = String::new();
            let _ = errors_pipe.read_to_string(&mut errors);
            errors
        });
        let mut output = Vec::new();
        let read = output_pipe.read_to_end(&mut output);
        (read.map(|_| output), errors.join().unwrap_or_default())
    });
    let output = output?;
    let status = child.wait()?;
    if !status.success() || output.is_empty() {
        let reason = match errors.trim() {
            "" => format!("ffmpeg gave no picture ({status})"),
            said => format!("ffmpeg says: {said}"),
        };
        return Err(Error::Decode { reason });
    }
    Ok(output)
}
