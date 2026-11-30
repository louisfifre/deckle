//! HEIF, the container behind .heic photos.
//!
//! A photo is a list of items (a picture, a tile of a picture, a thumbnail,
//! the camera's Exif data), each with its bytes somewhere in the file and
//! properties (size, rotation, colour, decoder configuration) attached. This
//! reader finds the primary item, the one a viewer shows, and returns its
//! compressed tiles without decoding any pixel.

mod reader;

use std::path::Path;

use crate::{Codec, Error, KeyFrame, Result};
use reader::{BoxRef, Cursor};

/// The picture an HEIC photo shows, still compressed.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct HeifPicture {
    /// The size of the whole picture, before rotation (`ispe` of the primary
    /// item).
    pub width: u32,
    pub height: u32,
    /// Anticlockwise rotation to apply for display, in degrees: 0, 90, 180 or
    /// 270 (`irot`).
    pub rotation_degrees: u16,
    pub colour: Option<Colour>,
    /// The tiles, row by row. A photo stored in one piece is a grid of one row
    /// and one column.
    pub rows: u32,
    pub columns: u32,
    pub tiles: Vec<KeyFrame>,
}

/// How the colours of a picture are to be read.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Colour {
    /// Colour described by code points (ITU-T H.273): primaries, transfer,
    /// matrix.
    Nclx { primaries: u16, transfer: u16, matrix: u16, full_range: bool },
    /// An ICC profile.
    Icc(Vec<u8>),
}

/// Where the bytes of an item are: pieces ("extents") of the file, or of the
/// `idat` box, joined in order.
struct Location {
    item: u32,
    /// 0: offsets are in the file. 1: offsets are in `idat`.
    method: u16,
    /// (offset, length) of each extent, the base offset already added.
    extents: Vec<(u64, u64)>,
}

/// What the `meta` box says of the items.
struct Meta<'a> {
    offset: u64,
    primary: Option<u32>,
    types: Vec<(u32, [u8; 4])>,
    locations: Vec<Location>,
    idat: Option<BoxRef<'a>>,
    /// (item, the items it is made of) for each `dimg` reference.
    tiles: Vec<(u32, Vec<u32>)>,
    properties: Vec<BoxRef<'a>>,
    /// (item, 1-based indexes in `properties`).
    associations: Vec<(u32, Vec<u16>)>,
}

/// Reads the primary picture of an HEIC photo.
pub fn primary_picture(bytes: &[u8]) -> Result<HeifPicture> {
    let meta = read_meta(bytes)?;
    let missing = |reason| Error::Malformed { offset: meta.offset, reason };
    let primary = meta.primary.ok_or_else(|| missing("the photo names no primary item"))?;

    let (rows, columns, tiles) = match meta.item_type(primary) {
        Some(b"hvc1") => (1, 1, vec![meta.tile(bytes, primary)?]),
        Some(b"grid") => {
            let (offset, data) = meta.item_data(bytes, primary)?;
            let mut grid = Cursor::new(&data, offset);
            if grid.u8()? != 0 {
                return Err(grid.malformed("the grid has a version this reader does not know"));
            }
            grid.u8()?; // flags: only the size of the output depends on them
            let rows = grid.u8()? as u32 + 1;
            let columns = grid.u8()? as u32 + 1;
            let ids = meta
                .tiles
                .iter()
                .find(|(from, _)| *from == primary)
                .map(|(_, to)| to)
                .ok_or_else(|| missing("the grid lists no tiles"))?;
            if ids.len() as u64 != rows as u64 * columns as u64 {
                return Err(missing("the grid lists a number of tiles that is not rows times columns"));
            }
            let mut tiles = Vec::new();
            for &id in ids {
                if meta.item_type(id) != Some(b"hvc1") {
                    return Err(Error::Unsupported { reason: "a tile is not an HEVC picture" });
                }
                tiles.push(meta.tile(bytes, id)?);
            }
            (rows, columns, tiles)
        }
        _ => return Err(Error::Unsupported { reason: "the photo is not an HEVC picture" }),
    };

    let ispe = meta
        .property(primary, b"ispe")
        .ok_or_else(|| missing("the primary item has no size"))?;
    let mut size = ispe.cursor();
    size.full()?;
    let width = size.u32()?;
    let height = size.u32()?;

    let rotation_degrees = match meta.property(primary, b"irot") {
        Some(irot) => (irot.cursor().u8()? & 3) as u16 * 90,
        None => 0,
    };
    let colour = match meta.property(primary, b"colr") {
        Some(colr) => read_colour(colr)?,
        None => None,
    };

    Ok(HeifPicture { width, height, rotation_degrees, colour, rows, columns, tiles })
}

/// Reads the primary picture of an HEIC file. The whole file is read into
/// memory: a photo takes a few megabytes.
pub fn primary_picture_file(path: &Path) -> Result<HeifPicture> {
    primary_picture(&std::fs::read(path)?)
}

fn read_colour(colr: BoxRef) -> Result<Option<Colour>> {
    let mut c = colr.cursor();
    Ok(match &c.kind()? {
        b"nclx" => Some(Colour::Nclx {
            primaries: c.u16()?,
            transfer: c.u16()?,
            matrix: c.u16()?,
            full_range: c.u8()? & 0x80 != 0,
        }),
        b"prof" | b"rICC" => Some(Colour::Icc(c.rest().to_vec())),
        _ => None,
    })
}

impl<'a> Meta<'a> {
    fn item_type(&self, item: u32) -> Option<&[u8; 4]> {
        self.types.iter().find(|(id, _)| *id == item).map(|(_, kind)| kind)
    }

    /// The first property of `kind` attached to `item`.
    fn property(&self, item: u32, kind: &[u8; 4]) -> Option<BoxRef<'a>> {
        self.associations
            .iter()
            .filter(|(id, _)| *id == item)
            .flat_map(|(_, indexes)| indexes)
            .filter_map(|&index| self.properties.get((index as usize).checked_sub(1)?))
            .find(|property| &property.kind == kind)
            .copied()
    }

    /// The bytes of an item, and the offset in the file where they start.
    fn item_data(&self, file: &[u8], item: u32) -> Result<(u64, Vec<u8>)> {
        let missing = |reason| Error::Malformed { offset: self.offset, reason };
        let location = self
            .locations
            .iter()
            .find(|location| location.item == item)
            .ok_or_else(|| missing("an item has no location"))?;
        let (source, base) = match location.method {
            0 => (file, 0),
            1 => {
                let idat = self.idat.ok_or_else(|| missing("an item is in a missing idat box"))?;
                (idat.content, idat.offset)
            }
            _ => {
                return Err(Error::Unsupported {
                    reason: "an item is built in a way this reader does not follow",
                });
            }
        };
        let mut data = Vec::new();
        let mut first = base;
        for (index, &(offset, length)) in location.extents.iter().enumerate() {
            let at = base.saturating_add(offset);
            let past_end = || Error::Malformed { offset: at, reason: "an extent runs past the end of the file" };
            let start = usize::try_from(offset).ok().filter(|&s| s <= source.len()).ok_or_else(past_end)?;
            let end = match length {
                0 => source.len(),
                length => usize::try_from(length)
                    .ok()
                    .and_then(|length| start.checked_add(length))
                    .filter(|&end| end <= source.len())
                    .ok_or_else(past_end)?,
            };
            if index == 0 {
                first = at;
            }
            data.extend_from_slice(&source[start..end]);
        }
        Ok((first, data))
    }

    /// An `hvc1` item as a key frame.
    fn tile(&self, file: &[u8], item: u32) -> Result<KeyFrame> {
        let hvcc = self
            .property(item, b"hvcC")
            .ok_or(Error::Malformed { offset: self.offset, reason: "a picture has no decoder configuration" })?;
        let (_, data) = self.item_data(file, item)?;
        Ok(KeyFrame { codec: Codec::Hevc, decoder_config: hvcc.content.to_vec(), data })
    }
}

/// Checks the file declares an HEIF brand, then reads its `meta` box.
fn read_meta(file: &[u8]) -> Result<Meta<'_>> {
    let mut top = Cursor::new(file, 0);
    let ftyp = match top.next_box() {
        Ok(Some(first)) if &first.kind == b"ftyp" => first,
        _ => return Err(Error::NotHeif { found: None }),
    };
    let mut brands = ftyp.cursor();
    let major = brands.kind().map_err(|_| Error::NotHeif { found: None })?;
    brands.u32()?;
    let mut accepted = [b"heic", b"heix", b"mif1"].contains(&&major);
    while let Ok(brand) = brands.kind() {
        accepted |= [b"heic", b"heix", b"mif1"].contains(&&brand);
    }
    if !accepted {
        return Err(Error::NotHeif { found: Some(String::from_utf8_lossy(&major).into_owned()) });
    }

    let meta_box = loop {
        match top.next_box()? {
            Some(found) if &found.kind == b"meta" => break found,
            Some(_) => {}
            None => return Err(Error::Malformed { offset: 0, reason: "the file has no meta box" }),
        }
    };
    let mut meta = Meta {
        offset: meta_box.offset,
        primary: None,
        types: Vec::new(),
        locations: Vec::new(),
        idat: None,
        tiles: Vec::new(),
        properties: Vec::new(),
        associations: Vec::new(),
    };
    let mut children = meta_box.cursor();
    children.full()?;
    while let Some(child) = children.next_box()? {
        match &child.kind {
            b"pitm" => {
                let mut c = child.cursor();
                let (version, _) = c.full()?;
                meta.primary = Some(c.id(version != 0)?);
            }
            b"iinf" => read_iinf(child, &mut meta)?,
            b"iloc" => read_iloc(child, &mut meta)?,
            b"idat" => meta.idat = Some(child),
            b"iref" => read_iref(child, &mut meta)?,
            b"iprp" => {
                let mut c = child.cursor();
                while let Some(inner) = c.next_box()? {
                    match &inner.kind {
                        b"ipco" => {
                            let mut p = inner.cursor();
                            while let Some(property) = p.next_box()? {
                                meta.properties.push(property);
                            }
                        }
                        b"ipma" => read_ipma(inner, &mut meta)?,
                        _ => {}
                    }
                }
            }
            _ => {}
        }
    }
    Ok(meta)
}

fn read_iinf(iinf: BoxRef, meta: &mut Meta) -> Result<()> {
    let mut c = iinf.cursor();
    let (version, _) = c.full()?;
    if version == 0 {
        c.u16()?;
    } else {
        c.u32()?;
    }
    while let Some(infe) = c.next_box()? {
        let mut e = infe.cursor();
        let (version, _) = e.full()?;
        // Versions 0 and 1 have no item type.
        if &infe.kind == b"infe" && version >= 2 {
            let id = e.id(version >= 3)?;
            e.u16()?; // item_protection_index
            meta.types.push((id, e.kind()?));
        }
    }
    Ok(())
}

fn read_iloc(iloc: BoxRef, meta: &mut Meta) -> Result<()> {
    let mut c = iloc.cursor();
    let (version, _) = c.full()?;
    let sizes = c.u16()?;
    let offset_size = (sizes >> 12) as usize;
    let length_size = (sizes >> 8 & 15) as usize;
    let base_size = (sizes >> 4 & 15) as usize;
    let index_size = if version >= 1 { (sizes & 15) as usize } else { 0 };
    let count = if version < 2 { c.u16()? as u32 } else { c.u32()? };
    for _ in 0..count {
        let item = c.id(version >= 2)?;
        let method = if version >= 1 { c.u16()? & 15 } else { 0 };
        c.u16()?; // data_reference_index: 0, the data is in this file
        let base = c.uint(base_size)?;
        let mut extents = Vec::new();
        for _ in 0..c.u16()? {
            c.uint(index_size)?;
            let offset = c.uint(offset_size)?;
            let length = c.uint(length_size)?;
            let offset = base
                .checked_add(offset)
                .ok_or_else(|| c.malformed("an extent starts beyond what a file can hold"))?;
            extents.push((offset, length));
        }
        meta.locations.push(Location { item, method, extents });
    }
    Ok(())
}

fn read_iref(iref: BoxRef, meta: &mut Meta) -> Result<()> {
    let mut c = iref.cursor();
    let (version, _) = c.full()?;
    while let Some(reference) = c.next_box()? {
        if &reference.kind != b"dimg" {
            continue;
        }
        let mut r = reference.cursor();
        let from = r.id(version != 0)?;
        let mut to = Vec::new();
        for _ in 0..r.u16()? {
            to.push(r.id(version != 0)?);
        }
        meta.tiles.push((from, to));
    }
    Ok(())
}

fn read_ipma(ipma: BoxRef, meta: &mut Meta) -> Result<()> {
    let mut c = ipma.cursor();
    let (version, flags) = c.full()?;
    for _ in 0..c.u32()? {
        let item = c.id(version != 0)?;
        let mut indexes = Vec::new();
        for _ in 0..c.u8()? {
            // The top bit says the property is essential: not needed here.
            indexes.push(if flags & 1 != 0 { c.u16()? & 0x7fff } else { (c.u8()? & 0x7f) as u16 });
        }
        meta.associations.push((item, indexes));
    }
    Ok(())
}
