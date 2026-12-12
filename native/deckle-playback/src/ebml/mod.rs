//! EBML, the binary layout Matroska files are written in.
//!
//! An EBML file is a tree of elements. Each element is three things in a row:
//! an identifier that says what it is, a size that says how many bytes its
//! content takes, then the content. The content is either a value (a number,
//! a text) or other elements. A reader that does not know an identifier can
//! still step over the element, because the size is always there.
//!
//! Specification: RFC 8794.

mod element;
mod vint;

pub use element::{ElementHeader, ElementReader};
pub(crate) use vint::{announced_length, size_value};
