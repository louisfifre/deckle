use std::fmt;
use std::io;

pub type Result<T> = std::result::Result<T, Error>;

#[derive(Debug)]
pub enum Error {
    Io(io::Error),

    NotMatroska { found: Option<String> },

    Malformed { offset: u64, reason: &'static str },

    TracksNotFound,

    NotHeif { found: Option<String> },

    Unsupported { reason: &'static str },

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
