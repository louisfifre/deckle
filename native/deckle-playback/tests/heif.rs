//! Reading the primary picture of HEIC photos. No HEIC file is at hand, so
//! each test writes the bytes of the file it reads.

use deckle_playback::heif::{Colour, primary_picture};
use deckle_playback::{Codec, Error};

fn boxed(kind: &[u8; 4], content: &[u8]) -> Vec<u8> {
    let mut out = ((content.len() + 8) as u32).to_be_bytes().to_vec();
    out.extend_from_slice(kind);
    out.extend_from_slice(content);
    out
}

fn full_box(kind: &[u8; 4], version: u8, flags: u32, content: &[u8]) -> Vec<u8> {
    let mut body = vec![version];
    body.extend_from_slice(&flags.to_be_bytes()[1..]);
    body.extend_from_slice(content);
    boxed(kind, &body)
}

fn ftyp(major: &[u8; 4], compatible: &[&[u8; 4]]) -> Vec<u8> {
    let mut content = major.to_vec();
    content.extend_from_slice(&0u32.to_be_bytes());
    for brand in compatible {
        content.extend_from_slice(*brand);
    }
    boxed(b"ftyp", &content)
}

/// A file: ftyp, meta, then an mdat. `meta_children` gets the offset of the
/// mdat's content, which the item locations need.
fn file(meta_children: impl Fn(u32) -> Vec<u8>, mdat: &[u8]) -> Vec<u8> {
    let head = ftyp(b"heic", &[b"mif1"]);
    let meta_len = full_box(b"meta", 0, 0, &meta_children(0)).len();
    let start = (head.len() + meta_len + 8) as u32;
    let mut out = head;
    out.extend(full_box(b"meta", 0, 0, &meta_children(start)));
    out.extend(boxed(b"mdat", mdat));
    out
}

fn infe(id: u32, kind: &[u8; 4], wide: bool) -> Vec<u8> {
    let mut content = if wide { id.to_be_bytes().to_vec() } else { (id as u16).to_be_bytes().to_vec() };
    content.extend_from_slice(&[0, 0]);
    content.extend_from_slice(kind);
    content.push(0);
    full_box(b"infe", if wide { 3 } else { 2 }, 0, &content)
}

fn iinf(entries: &[Vec<u8>]) -> Vec<u8> {
    let mut content = (entries.len() as u16).to_be_bytes().to_vec();
    entries.iter().for_each(|entry| content.extend_from_slice(entry));
    full_box(b"iinf", 0, 0, &content)
}

/// Items are (id, construction method, offset, length), one extent each,
/// offsets and lengths on 4 bytes.
fn iloc(version: u8, items: &[(u32, u16, u32, u32)]) -> Vec<u8> {
    let mut content = vec![0x44, 0x00];
    if version < 2 {
        content.extend_from_slice(&(items.len() as u16).to_be_bytes());
    } else {
        content.extend_from_slice(&(items.len() as u32).to_be_bytes());
    }
    for &(id, method, offset, length) in items {
        if version < 2 {
            content.extend_from_slice(&(id as u16).to_be_bytes());
        } else {
            content.extend_from_slice(&id.to_be_bytes());
        }
        if version >= 1 {
            content.extend_from_slice(&method.to_be_bytes());
        }
        content.extend_from_slice(&0u16.to_be_bytes());
        content.extend_from_slice(&1u16.to_be_bytes());
        content.extend_from_slice(&offset.to_be_bytes());
        content.extend_from_slice(&length.to_be_bytes());
    }
    full_box(b"iloc", version, 0, &content)
}

fn dimg(from: u16, to: &[u16]) -> Vec<u8> {
    let mut content = from.to_be_bytes().to_vec();
    content.extend_from_slice(&(to.len() as u16).to_be_bytes());
    to.iter().for_each(|id| content.extend_from_slice(&id.to_be_bytes()));
    full_box(b"iref", 0, 0, &boxed(b"dimg", &content))
}

fn ispe(width: u32, height: u32) -> Vec<u8> {
    let mut content = width.to_be_bytes().to_vec();
    content.extend_from_slice(&height.to_be_bytes());
    full_box(b"ispe", 0, 0, &content)
}

fn hvcc(marker: u8) -> Vec<u8> {
    boxed(b"hvcC", &[marker; 23])
}

fn nclx() -> Vec<u8> {
    let mut content = b"nclx".to_vec();
    for value in [9u16, 16, 9] {
        content.extend_from_slice(&value.to_be_bytes());
    }
    content.push(0x80);
    boxed(b"colr", &content)
}

fn iprp(properties: &[Vec<u8>], ipma: Vec<u8>) -> Vec<u8> {
    let ipco = boxed(b"ipco", &properties.concat());
    boxed(b"iprp", &[ipco, ipma].concat())
}

/// Associations are (item, property indexes), with 7-bit indexes.
fn ipma_narrow(entries: &[(u16, Vec<u8>)]) -> Vec<u8> {
    let mut content = (entries.len() as u32).to_be_bytes().to_vec();
    for (id, indexes) in entries {
        content.extend_from_slice(&id.to_be_bytes());
        content.push(indexes.len() as u8);
        content.extend_from_slice(indexes);
    }
    full_box(b"ipma", 0, 0, &content)
}

fn pitm(id: u16) -> Vec<u8> {
    full_box(b"pitm", 0, 0, &id.to_be_bytes())
}

fn single_picture() -> Vec<u8> {
    file(
        |mdat| {
            [
                pitm(1),
                iinf(&[infe(1, b"hvc1", false)]),
                iloc(0, &[(1, 0, mdat + 2, 5)]),
                iprp(&[ispe(4000, 3000), hvcc(7), nclx()], ipma_narrow(&[(1, vec![1, 2, 3])])),
            ]
            .concat()
        },
        b"xxPICTUREyy",
    )
}

#[test]
fn reads_a_single_hevc_picture() {
    let picture = primary_picture(&single_picture()).unwrap();
    assert_eq!((picture.width, picture.height), (4000, 3000));
    assert_eq!((picture.rows, picture.columns), (1, 1));
    assert_eq!(picture.rotation_degrees, 0);
    assert_eq!(
        picture.colour,
        Some(Colour::Nclx { primaries: 9, transfer: 16, matrix: 9, full_range: true })
    );
    assert_eq!(picture.tiles.len(), 1);
    assert_eq!(picture.tiles[0].codec, Codec::Hevc);
    assert_eq!(picture.tiles[0].decoder_config, vec![7; 23]);
    assert_eq!(picture.tiles[0].data, b"PICTU");
}

#[test]
fn reads_a_grid_whose_description_is_in_idat() {
    let bytes = file(
        |mdat| {
            let mut entries = vec![infe(1, b"grid", false)];
            (2..=5).for_each(|id| entries.push(infe(id, b"hvc1", false)));
            let mut locations = vec![(1, 1, 0, 8)];
            (0..4).for_each(|n| locations.push((n as u32 + 2, 0, mdat + n as u32 * 3, 3)));
            let irot = boxed(b"irot", &[1]);
            [
                pitm(1),
                iinf(&entries),
                iloc(1, &locations),
                boxed(b"idat", &[0, 0, 1, 1, 0x01, 0x00, 0x00, 0x80]),
                dimg(1, &[2, 3, 4, 5]),
                iprp(
                    &[ispe(256, 128), irot, hvcc(9)],
                    ipma_narrow(&[(1, vec![1, 2]), (2, vec![3]), (3, vec![3]), (4, vec![3]), (5, vec![3])]),
                ),
            ]
            .concat()
        },
        b"aaabbbcccddd",
    );
    let picture = primary_picture(&bytes).unwrap();
    assert_eq!((picture.width, picture.height), (256, 128));
    assert_eq!((picture.rows, picture.columns), (2, 2));
    assert_eq!(picture.rotation_degrees, 90);
    assert_eq!(picture.colour, None);
    let data: Vec<&[u8]> = picture.tiles.iter().map(|tile| tile.data.as_slice()).collect();
    assert_eq!(data, [b"aaa".as_slice(), b"bbb", b"ccc", b"ddd"]);
    assert!(picture.tiles.iter().all(|tile| tile.decoder_config == vec![9; 23]));
}

#[test]
fn reads_wide_item_ids_and_wide_associations() {
    let bytes = file(
        |mdat| {
            let mut ipma = 1u32.to_be_bytes().to_vec();
            ipma.extend_from_slice(&70000u32.to_be_bytes());
            ipma.push(2);
            ipma.extend_from_slice(&0x8001u16.to_be_bytes()); // essential
            ipma.extend_from_slice(&2u16.to_be_bytes());
            [
                full_box(b"pitm", 1, 0, &70000u32.to_be_bytes()),
                iinf(&[infe(70000, b"hvc1", true)]),
                iloc(2, &[(70000, 0, mdat, 4)]),
                iprp(&[ispe(10, 20), hvcc(1)], full_box(b"ipma", 1, 1, &ipma)),
            ]
            .concat()
        },
        b"DATA",
    );
    let picture = primary_picture(&bytes).unwrap();
    assert_eq!((picture.width, picture.height), (10, 20));
    assert_eq!(picture.tiles[0].data, b"DATA");
}

#[test]
fn refuses_a_file_that_is_not_heif() {
    let mut bytes = ftyp(b"isom", &[b"mp42"]);
    bytes.extend(full_box(b"meta", 0, 0, &[]));
    match primary_picture(&bytes) {
        Err(Error::NotHeif { found }) => assert_eq!(found.as_deref(), Some("isom")),
        other => panic!("{other:?}"),
    }
    assert!(matches!(primary_picture(b"not a file"), Err(Error::NotHeif { found: None })));
}

#[test]
fn a_truncated_file_is_malformed() {
    let bytes = single_picture();
    // The picture is cut inside its extent, then cut everywhere else too.
    assert!(matches!(
        primary_picture(&bytes[..bytes.len() - 5]),
        Err(Error::Malformed { .. })
    ));
    for length in 0..bytes.len() {
        let _ = primary_picture(&bytes[..length]);
    }
}
