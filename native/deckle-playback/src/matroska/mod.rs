//! Matroska, the container behind `.mkv` files.
//!
//! A container holds several tracks side by side (an image track, sound
//! tracks, subtitle tracks) and says what each one is. Matroska writes all of
//! it in EBML. A file opens with a short header that names its type, then one
//! large element, the Segment, that holds everything else: the file's general
//! information, its track list, then the media itself in Clusters.
//!
//! Specification: RFC 9559.

mod description;
mod ids;
mod key_frame;
mod track;

pub use description::{FileDescription, describe, describe_file};
pub use key_frame::{FirstKeyFrame, first_key_frame, first_key_frame_file};
pub use track::{AudioSettings, ContentEncoding, Track, TrackKind, VideoSettings};
