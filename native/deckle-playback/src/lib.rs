//! Deckle's playback core: from a media file to the samples and frames it
//! carries.
//!
//! The core knows nothing of the system it runs on. A file comes in as bytes,
//! and what the file declares and holds comes out as plain values. The doors
//! to a system's sound and image outputs live outside this crate.

// A file is untrusted input. Reading one must never be able to touch memory
// it was not given, so this crate holds no unsafe code at all.
#![forbid(unsafe_code)]

pub mod ebml;
mod error;
pub mod heif;
pub mod hevc;
mod key_frame;
pub mod matroska;
mod picture;

pub use error::{Error, Result};
pub use key_frame::{Codec, KeyFrame};
pub use picture::{Chroma, Picture, PixelFormat};
