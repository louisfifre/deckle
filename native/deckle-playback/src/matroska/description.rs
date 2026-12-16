use std::fs::File;
use std::io::{BufReader, Read, Seek};
use std::path::Path;

use super::ids;
use super::track::{Track, read_tracks};
use crate::ebml::{ElementHeader, ElementReader};
use crate::{Error, Result};

pub(super) const DEFAULT_TIMESTAMP_SCALE: u64 = 1_000_000;

#[derive(Debug, Clone, PartialEq)]
pub struct FileDescription {
    pub title: Option<String>,
    pub duration_seconds: Option<f64>,
    pub muxing_app: Option<String>,
    pub writing_app: Option<String>,
    pub tracks: Vec<Track>,
}

pub fn describe_file(path: &Path) -> Result<FileDescription> {
    describe(BufReader::new(File::open(path)?))
}

pub fn describe<R: Read + Seek>(source: R) -> Result<FileDescription> {
    let mut reader = ElementReader::new(source)?;
    let file_end = reader.length();

    read_ebml_header(&mut reader, file_end)?;
    let segment = find_segment(&mut reader, file_end)?;

    let mut info = None;
    let mut tracks = None;
    while reader.position() < segment.end && (info.is_none() || tracks.is_none()) {
        let child = reader.read_header(segment.end)?;
        match child.id {
            ids::INFO => info = Some(read_info(&mut reader, &child)?.0),
            ids::TRACKS => tracks = Some(read_tracks(&mut reader, &child)?),
            ids::CLUSTER => break,
            _ => reader.skip(&child)?,
        }
    }

    let info = info.unwrap_or_default();
    Ok(FileDescription {
        title: info.title,
        duration_seconds: info.duration_seconds,
        muxing_app: info.muxing_app,
        writing_app: info.writing_app,
        tracks: tracks.ok_or(Error::TracksNotFound)?,
    })
}

pub(super) fn read_ebml_header<R: Read + Seek>(reader: &mut ElementReader<R>, file_end: u64) -> Result<()> {
    let header = match reader.read_header(file_end) {
        Ok(header) if header.id == ids::EBML_HEADER => header,
        Ok(_) | Err(Error::Malformed { .. }) => return Err(Error::NotMatroska { found: None }),
        Err(error) => return Err(error),
    };

    let mut doc_type = None;
    while reader.position() < header.end {
        let child = reader.read_header(header.end)?;
        match child.id {
            ids::DOC_TYPE => doc_type = Some(reader.read_text(&child)?),
            _ => reader.skip(&child)?,
        }
    }

    match doc_type.as_deref() {
        Some("matroska" | "webm") => Ok(()),
        _ => Err(Error::NotMatroska { found: doc_type }),
    }
}

pub(super) fn find_segment<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    file_end: u64,
) -> Result<ElementHeader> {
    while reader.position() < file_end {
        let element = reader.read_header(file_end)?;
        if element.id == ids::SEGMENT {
            return Ok(element);
        }
        reader.skip(&element)?;
    }
    Err(Error::Malformed { offset: file_end, reason: "the file holds a header and nothing else" })
}

#[derive(Default)]
pub(super) struct Info {
    title: Option<String>,
    duration_seconds: Option<f64>,
    muxing_app: Option<String>,
    writing_app: Option<String>,
}

pub(super) fn read_info<R: Read + Seek>(
    reader: &mut ElementReader<R>,
    info: &ElementHeader,
) -> Result<(Info, u64)> {
    let mut timestamp_scale = DEFAULT_TIMESTAMP_SCALE;
    let mut duration = None;
    let mut read = Info::default();

    while reader.position() < info.end {
        let child = reader.read_header(info.end)?;
        match child.id {
            ids::TIMESTAMP_SCALE => timestamp_scale = reader.read_unsigned(&child)?,
            ids::DURATION => duration = Some(reader.read_float(&child)?),
            ids::TITLE => read.title = Some(reader.read_text(&child)?),
            ids::MUXING_APP => read.muxing_app = Some(reader.read_text(&child)?),
            ids::WRITING_APP => read.writing_app = Some(reader.read_text(&child)?),
            _ => reader.skip(&child)?,
        }
    }

    read.duration_seconds = duration.map(|duration| duration * timestamp_scale as f64 / 1e9);
    Ok((read, timestamp_scale))
}
