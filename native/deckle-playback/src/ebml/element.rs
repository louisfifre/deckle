use std::io::{self, Read, Seek, SeekFrom};

use super::vint;
use crate::{Error, Result};

const MAX_TEXT_LENGTH: u64 = 64 * 1024;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct ElementHeader {
    pub id: u32,
    pub start: u64,
    pub end: u64,
}

impl ElementHeader {
    pub fn content_length(&self) -> u64 {
        self.end - self.start
    }
}

pub struct ElementReader<R> {
    source: R,
    position: u64,
    length: u64,
}

impl<R: Read + Seek> ElementReader<R> {
    pub fn new(mut source: R) -> Result<Self> {
        let length = source.seek(SeekFrom::End(0))?;
        source.seek(SeekFrom::Start(0))?;
        Ok(Self { source, position: 0, length })
    }

    pub fn position(&self) -> u64 {
        self.position
    }

    pub fn length(&self) -> u64 {
        self.length
    }

    pub fn read_header(&mut self, parent_end: u64) -> Result<ElementHeader> {
        let header_offset = self.position;

        let mut id_bytes = [0u8; vint::MAX_ID_LENGTH];
        let id_length = self.read_vint(&mut id_bytes, "an identifier is longer than four bytes")?;
        let id = vint::id_value(&id_bytes[..id_length]);

        let mut size_bytes = [0u8; vint::MAX_SIZE_LENGTH];
        let size_length = self.read_vint(&mut size_bytes, "a size is longer than eight bytes")?;
        let size = vint::size_value(&size_bytes[..size_length]);

        let start = self.position;
        let end = match size {
            Some(size) => start.checked_add(size).filter(|&end| end <= parent_end).ok_or(
                Error::Malformed {
                    offset: header_offset,
                    reason: "an element runs past the end of the element that holds it",
                },
            )?,
            None => parent_end,
        };
        Ok(ElementHeader { id, start, end })
    }

    pub fn skip(&mut self, header: &ElementHeader) -> Result<()> {
        debug_assert!(self.position <= header.end);
        let remaining = header.end - self.position;
        self.source.seek_relative(remaining as i64)?;
        self.position = header.end;
        Ok(())
    }

    pub fn read_unsigned(&mut self, header: &ElementHeader) -> Result<u64> {
        let length = header.content_length();
        if length > 8 {
            return Err(self.malformed_at(header.start, "an integer is longer than eight bytes"));
        }
        let mut bytes = [0u8; 8];
        let bytes = &mut bytes[..length as usize];
        self.read_exact(bytes)?;
        Ok(bytes.iter().fold(0, |value, &byte| (value << 8) | u64::from(byte)))
    }

    pub fn read_float(&mut self, header: &ElementHeader) -> Result<f64> {
        match header.content_length() {
            0 => Ok(0.0),
            4 => {
                let mut bytes = [0u8; 4];
                self.read_exact(&mut bytes)?;
                Ok(f64::from(f32::from_be_bytes(bytes)))
            }
            8 => {
                let mut bytes = [0u8; 8];
                self.read_exact(&mut bytes)?;
                Ok(f64::from_be_bytes(bytes))
            }
            _ => Err(self.malformed_at(header.start, "a number is not four or eight bytes long")),
        }
    }

    pub fn read_text(&mut self, header: &ElementHeader) -> Result<String> {
        let length = header.content_length();
        if length > MAX_TEXT_LENGTH {
            return Err(self.malformed_at(header.start, "a text is longer than 64 KiB"));
        }
        let mut bytes = vec![0u8; length as usize];
        self.read_exact(&mut bytes)?;
        let text_end = bytes.iter().position(|&byte| byte == 0).unwrap_or(bytes.len());
        Ok(String::from_utf8_lossy(&bytes[..text_end]).into_owned())
    }

    pub fn read_bytes(&mut self, header: &ElementHeader, max_length: u64) -> Result<Vec<u8>> {
        let length = header.content_length();
        if length > max_length {
            return Err(
                self.malformed_at(header.start, "an element is longer than the reader accepts")
            );
        }
        let mut bytes = vec![0u8; length as usize];
        self.read_exact(&mut bytes)?;
        Ok(bytes)
    }

    fn read_vint(&mut self, buffer: &mut [u8], too_long: &'static str) -> Result<usize> {
        let offset = self.position;
        self.read_exact(&mut buffer[..1])?;
        let length = vint::announced_length(buffer[0])
            .filter(|&length| length <= buffer.len())
            .ok_or(Error::Malformed { offset, reason: too_long })?;
        self.read_exact(&mut buffer[1..length])?;
        Ok(length)
    }

    fn read_exact(&mut self, buffer: &mut [u8]) -> Result<()> {
        match self.source.read_exact(buffer) {
            Ok(()) => {
                self.position += buffer.len() as u64;
                Ok(())
            }
            Err(error) if error.kind() == io::ErrorKind::UnexpectedEof => {
                Err(self.malformed_at(self.position, "the file ends in the middle of an element"))
            }
            Err(error) => Err(Error::Io(error)),
        }
    }

    fn malformed_at(&self, offset: u64, reason: &'static str) -> Error {
        Error::Malformed { offset, reason }
    }
}
