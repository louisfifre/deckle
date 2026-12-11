use crate::{Error, Result};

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

    pub fn id(&mut self, wide: bool) -> Result<u32> {
        if wide { self.u32() } else { Ok(self.u16()? as u32) }
    }

    pub fn full(&mut self) -> Result<(u8, u32)> {
        let version = self.u8()?;
        let flags = u32::from_be_bytes([0, self.u8()?, self.u8()?, self.u8()?]);
        Ok((version, flags))
    }

    pub fn next_box(&mut self) -> Result<Option<BoxRef<'a>>> {
        if self.is_empty() {
            return Ok(None);
        }
        let start = self.offset();
        let size = self.u32()? as u64;
        let kind = self.kind()?;
        let (size, header) = match size {
            1 => (self.u64()?, 16),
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
