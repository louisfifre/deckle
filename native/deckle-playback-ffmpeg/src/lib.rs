//! Decodes a key frame into a picture by running the ffmpeg program.
//!
//! This is the reference decoder of Deckle's playback core. It fills the
//! decoder's boundary, `fn(&KeyFrame) -> Result<Picture>`, so that a decoder
//! written in Rust later fills the same one and is compared with it picture
//! for picture.
//!
//! FFmpeg is not linked. The ffmpeg program found on PATH is started for each
//! picture: it reads the key frame as a raw H.264 or H.265 stream on its input
//! and writes the decoded picture as YUV4MPEG on its output. Nothing in
//! between converts the picture.

#![forbid(unsafe_code)]

pub mod annex_b;
pub mod y4m;

use std::io::{self, Read, Write};
use std::process::{Command, Stdio};
use std::thread;

use deckle_playback::{Codec, Error, KeyFrame, Picture, Result};

/// Decodes one key frame with FFmpeg.
pub fn decode(key_frame: &KeyFrame) -> Result<Picture> {
    let stream = annex_b::annex_b(key_frame)?;
    let demuxer = match key_frame.codec {
        Codec::Hevc => "hevc",
        Codec::Avc => "h264",
    };
    let output = run_ffmpeg(&["-f", demuxer, "-i", "pipe:0"], &stream)?;
    y4m::read(&output)
}

/// Runs ffmpeg on `input` arguments, feeding it `stdin`, and returns the first
/// video picture it decodes, as YUV4MPEG. `-strict -1` lets YUV4MPEG carry
/// samples above 8 bits, which its first definition did not.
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

    // The input is written from a second thread while this one reads the
    // output, so that neither pipe can fill up and stall the other.
    let mut input_pipe = child.stdin.take().expect("stdin is piped");
    let mut output_pipe = child.stdout.take().expect("stdout is piped");
    let mut errors_pipe = child.stderr.take().expect("stderr is piped");
    let (output, errors) = thread::scope(|scope| {
        scope.spawn(move || {
            // ffmpeg may close its input early, after a refusal: what it says
            // on its error output explains it better than a broken pipe.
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
