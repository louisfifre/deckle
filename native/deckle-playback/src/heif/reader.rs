//! A bounds-checked reader over bytes, and the boxes (ISO base media file
//! format: a size, a four-letter type, then content) that HEIF is made of.

use crate::{Error, Result};

/// One box: its type and its content, with where the content starts in the
/// file.
#[derive(Clone, Copy)]
pub(super) struct BoxRef<'a> {
    pub kind: [u8; 4],
    pub content: &'a [u8],
    pub offset: u64,
}

impl<'a> BoxRef<'a> {
    pub fn cursor(&self) -> Cursor<'a> {
        Cursor::new(self.content, self.offset)
    }
}

/// A position in a slice that knows where the slice sits in the file, so an
/// error names a byte of the file and not of the box.
pub(super) struct Cursor<'a> {
    data: &'a [u8],
    base: u64,
    pos: usize,
}

impl<'a> Cursor<'a> {
    pub fn new(data: &'a [u8], base: u64) -> Self {
        Cursor { data, base, pos: 0 }
    }

    pub fn offset(&self) -> u64 {
        self.base + self.pos as u64
    }

    pub fn malformed(&self, reason: &'static str) -> Error {
        Error::Malformed { offset: self.offset(), reason }
    }

    pub fn is_empty(&self) -> bool {
        self.pos == self.data.len()
    }

    pub fn take(&mut self, count: usize) -> Result<&'a [u8]> {
        let end = self
            .pos
            .checked_add(count)
            .filter(|&end| end <= self.data.len())
            .ok_or_else(|| self.malformed("a field runs past the end of its box"))?;
        let bytes = &self.data[self.pos..end];
        self.pos = end;
        Ok(bytes)
    }

    pub fn rest(&mut self) -> &'a [u8] {
        let bytes = &self.data[self.pos..];
        self.pos = self.data.len();
        bytes
    }

    pub fn u8(&mut self) -> Result<u8> {
        Ok(self.take(1)?[0])
    }

    pub fn u16(&mut self) -> Result<u16> {
        Ok(u16::from_be_bytes(self.take(2)?.try_into().unwrap()))
    }

    pub fn u32(&mut self) -> Result<u32> {
        Ok(u32::from_be_bytes(self.take(4)?.try_into().unwrap()))
    }

    pub fn u64(&mut self) -> Result<u64> {
        Ok(u64::from_be_bytes(self.take(8)?.try_into().unwrap()))
    }

    /// An integer the file gives a width to: 0 (the value is 0), 4 or 8 bytes.
    pub fn uint(&mut self, size: usize) -> Result<u64> {
        match size {
            0 => Ok(0),
            4 => Ok(self.u32()? as u64),
            8 => self.u64(),
            _ => Err(self.malformed("a field has a size that is not 0, 4 or 8")),
        }
    }

    pub fn kind(&mut self) -> Result<[u8; 4]> {
        Ok(self.take(4)?.try_into().unwrap())
    }

    /// An item number, on 4 bytes when `wide`, else on 2.
    pub fn id(&mut self, wide: bool) -> Result<u32> {
        if wide { self.u32() } else { Ok(self.u16()? as u32) }
    }

    /// The version and the flags that open a "full" box.
    pub fn full(&mut self) -> Result<(u8, u32)> {
        let version = self.u8()?;
        let flags = u32::from_be_bytes([0, self.u8()?, self.u8()?, self.u8()?]);
        Ok((version, flags))
    }

    /// The next box, `None` at the end.
    pub fn next_box(&mut self) -> Result<Option<BoxRef<'a>>> {
        if self.is_empty() {
            return Ok(None);
        }
        let start = self.offset();
        let size = self.u32()? as u64;
        let kind = self.kind()?;
        let (size, header) = match size {
            1 => (self.u64()?, 16),
            // The box runs to the end of its parent.
            0 => ((self.data.len() - self.pos) as u64 + 8, 8),
            size => (size, 8),
        };
        let content_len = size
            .checked_sub(header)
            .ok_or(Error::Malformed { offset: start, reason: "a box is smaller than its header" })?;
        if content_len > (self.data.len() - self.pos) as u64 {
            return Err(Error::Malformed { offset: start, reason: "a box runs past the end of its parent" });
        }
        let offset = self.offset();
        let content = self.take(content_len as usize)?;
        Ok(Some(BoxRef { kind, content, offset }))
    }
}
