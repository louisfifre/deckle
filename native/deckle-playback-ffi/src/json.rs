//! Writes the few JSON values the door answers with. Safe code, no
//! dependency: the shapes are fixed, so a full serializer would only hide
//! what crosses the door.

/// A JSON string literal, quotes included.
pub fn string(value: &str) -> String {
    let mut out = String::with_capacity(value.len() + 2);
    out.push('"');
    for character in value.chars() {
        match character {
            '"' => out.push_str("\\\""),
            '\\' => out.push_str("\\\\"),
            '\n' => out.push_str("\\n"),
            '\r' => out.push_str("\\r"),
            '\t' => out.push_str("\\t"),
            // The other control characters have no short form. A raw one
            // would also let a NUL into a text that ends on NUL.
            control if (control as u32) < 0x20 => {
                out.push_str(&format!("\\u{:04X}", control as u32));
            }
            other => out.push(other),
        }
    }
    out.push('"');
    out
}

/// A JSON number. JSON has no infinity and no NaN, so those become null.
pub fn float(value: f64) -> String {
    if value.is_finite() { format!("{value}") } else { "null".to_string() }
}

/// `None` is null, anything else is written by `write`.
pub fn option<T>(value: Option<T>, write: impl FnOnce(T) -> String) -> String {
    value.map_or_else(|| "null".to_string(), write)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn escapes_quote_backslash_and_short_forms() {
        assert_eq!(string("a\"b\\c\nd\re\tf"), r#""a\"b\\c\nd\re\tf""#);
    }

    #[test]
    fn escapes_other_control_characters_as_unicode() {
        assert_eq!(string("\u{0}\u{1f}"), r#""\u0000\u001F""#);
    }

    #[test]
    fn keeps_non_ascii_text_as_it_is() {
        assert_eq!(string("é – 映画"), "\"é – 映画\"");
    }

    #[test]
    fn writes_finite_floats_with_display_and_others_as_null() {
        assert_eq!(float(0.25), "0.25");
        assert_eq!(float(48000.0), "48000");
        assert_eq!(float(f64::NAN), "null");
        assert_eq!(float(f64::INFINITY), "null");
    }

    #[test]
    fn writes_none_as_null() {
        assert_eq!(option(None::<u64>, |v| v.to_string()), "null");
        assert_eq!(option(Some(3u64), |v| v.to_string()), "3");
    }
}
