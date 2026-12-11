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
