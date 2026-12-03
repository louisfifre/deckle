use std::fmt;
use std::io;

pub type Result<T> = std::result::Result<T, Error>;

/// Why a file could not be read.
#[derive(Debug)]
pub enum Error {
    /// The system refused or failed the read.
    Io(io::Error),

    /// The file is not a Matroska file. `found` is what it declares instead,
    /// when it declares anything.
    NotMatroska { found: Option<String> },

    /// The bytes at `offset` do not follow the layout the format requires.
    Malformed { offset: u64, reason: &'static str },

    /// The file holds no track list before its first block of media. A file
    /// may legally keep the list at its end; this reader does not look there
    /// yet.
    TracksNotFound,

    /// The file is not an HEIF file (HEIC is HEIF holding HEVC pictures).
    /// `found` is the brand it declares instead, when it declares one.
    NotHeif { found: Option<String> },

    /// The file is well formed, but holds something this crate does not read
    /// yet: another codec, a compressed track, a construction it skips.
    Unsupported { reason: &'static str },

    /// A key frame could not be decoded into a picture. `reason` is the
    /// decoder's own word for it.
    Decode { reason: String },
}

impl fmt::Display for Error {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Error::Io(source) => write!(f, "the file could not be read: {source}"),
            Error::NotMatroska { found: Some(found) } => {
                write!(f, "the file declares the type '{found}', not Matroska")
            }
            Error::NotMatroska { found: None } => write!(f, "the file is not a Matroska file"),
            Error::Malformed { offset, reason } => {
                write!(f, "the file is damaged at byte {offset}: {reason}")
            }
            Error::TracksNotFound => {
                write!(f, "the file holds no track list before its media")
            }
            Error::NotHeif { found: Some(found) } => {
                write!(f, "the file declares the brand '{found}', not HEIF")
            }
            Error::NotHeif { found: None } => write!(f, "the file is not an HEIF file"),
            Error::Unsupported { reason } => write!(f, "this file is not read yet: {reason}"),
            Error::Decode { reason } => write!(f, "the picture could not be decoded: {reason}"),
        }
    }
}

impl std::error::Error for Error {
    fn source(&self) -> Option<&(dyn std::error::Error + 'static)> {
        match self {
            Error::Io(source) => Some(source),
            _ => None,
        }
    }
}

impl From<io::Error> for Error {
    fn from(source: io::Error) -> Self {
        Error::Io(source)
    }
}
