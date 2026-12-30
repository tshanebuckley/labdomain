//! The files in test-vectors/, which every version of labdomain reads alike, and splitting.

use labdomain::*;
use std::path::PathBuf;

fn vectors() -> Vec<(String, String, serde_json::Value)> {
    let dir = PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../test-vectors");
    let mut out = vec![];
    for f in std::fs::read_dir(dir).expect("run this from the labdomain repository").flatten().map(|f| f.path()) {
        // A .json with no .txt beside it is some other fixture, not a document vector.
        if f.extension().is_some_and(|e| e == "json") && f.with_extension("txt").exists() {
            let code = std::fs::read_to_string(f.with_extension("txt")).unwrap();
            let json = serde_json::from_str(&std::fs::read_to_string(&f).unwrap()).unwrap();
            out.push((f.file_name().unwrap().to_string_lossy().into(), code, json));
        }
    }
    assert!(out.len() >= 2);
    out
}

#[test]
fn reads_and_writes_the_vectors() {
    for (name, code, json) in vectors() {
        let doc = Doc::read(&code).unwrap_or_else(|e| panic!("{name}: {e}"));
        assert_eq!(serde_json::to_value(&doc).unwrap(), json, "{name}");
        assert_eq!(Doc::read(&doc.code()).unwrap(), doc, "{name}");
    }
}

#[test]
fn a_long_job_is_split_and_put_together_in_any_order() {
    let (_, code, _) = vectors().into_iter().find(|v| v.0 == "slides.json").unwrap();
    let mut doc = Doc::read(&code).unwrap();
    let one = doc.items[0].clone();
    // (Each has something of its own, so that they don't all pack into nothing.)
    doc.items = (0..60)
        .map(|i| Item { code: format!("SL-{i:04}"), label: format!("{:x}", 0x9E37_79B9_7F4A_7C15u64.wrapping_mul(i + 1)), ..one.clone() })
        .collect();
    let codes = doc.codes().unwrap();
    assert!(codes.len() > 1 && codes.iter().all(|c| c.len() <= CODE), "{:?}", codes.iter().map(String::len).collect::<Vec<_>>());
    let mut parts = Parts::default();
    let n = codes.len();
    for (i, c) in codes.iter().rev().enumerate() {
        let read = Doc::read(c).unwrap();
        assert!(!read.items.is_empty());
        if i == 0 {
            assert!(parts.add(read.clone()).is_err()); // the camera sees the same one twice
        }
        match parts.add(read) {
            Ok(whole) => assert!(i == n - 1 && whole == doc),
            Err((have, of)) => assert_eq!((have as usize, of as usize), (i + 1, n)),
        }
    }
}

#[test]
fn says_what_is_wrong() {
    let doc = Doc::labels("t", "", vec![Item::default()]);
    let good = doc.code();
    let why = |t: &str| Doc::read(t).unwrap_err().0;
    assert_eq!(why("LabelForge slide"), "not a labdomain code");
    assert!(why(good.trim_end_matches(':')).contains("cut off"));
    let mut bad = good.clone().into_bytes();
    bad[40] = if bad[40] == b'A' { b'B' } else { b'A' };
    assert!(why(&String::from_utf8(bad).unwrap()).contains("damaged"));
    assert!(why(&Doc { lab: 2, ..doc.clone() }.code()).contains("newer"));
    assert!(Doc::read(&format!("  {good}\r\n")).is_ok());
    let mut n = 1u32;
    let mut next = || {
        n ^= n << 13;
        n ^= n >> 17;
        n ^= n << 5;
        char::from(33 + (n % 90) as u8)
    };
    let huge = Item { code: "SL-1".into(), label: (0..6000).map(|_| next()).collect(), ..Default::default() };
    assert!(Doc::labels("t", "", vec![huge]).codes().unwrap_err().0.contains("SL-1"));
}

/// The name of a message carrying one of these documents lives here, so that programs which share
/// this vocabulary agree on it without agreeing anything with each other. Every binding must say the
/// same thing, or that agreement is only a hope; `test-vectors/link.json` is what they are all checked
/// against, this one included.
#[test]
fn every_binding_names_a_carried_document_alike() {
    let text = std::fs::read_to_string(std::path::Path::new(env!("CARGO_MANIFEST_DIR")).join("../test-vectors/link.json"))
        .expect("test-vectors/link.json");
    let want: serde_json::Value = serde_json::from_str(&text).expect("it is JSON");
    assert_eq!(want["kind"], labdomain::LINK_KIND);
    assert_eq!(want["field"], labdomain::LINK_FIELD);
    // It names the document, not the link: nothing here knows what carries it.
    assert!(labdomain::LINK_KIND.starts_with("labdomain."), "{}", labdomain::LINK_KIND);
}

/// Lineage is a list of codes, not a line of text.
///
/// It was `details["From"]` until labdomain 1: codes joined with commas, a well joined to its code
/// with a space, so `P-0001 A5` and a code containing a space read alike. A reader could print it
/// and not much else.
#[test]
fn what_a_thing_was_made_from_is_a_list_of_codes() {
    let (_, code, _) = vectors().into_iter().find(|v| v.0 == "tubes.json").unwrap();
    let doc = Doc::read(&code).unwrap();

    let from = &doc.items[0].made_from;
    assert_eq!(from.len(), 1);
    assert_eq!((from[0].code.as_str(), from[0].well.as_deref(), from[0].taken), ("P-0001", Some("A5"), Some(50000)));
    assert_eq!(from[0].named(), "P-0001 A5");

    // Several sources stay several, which the joined string could not promise.
    let two = &doc.items[1].made_from;
    assert_eq!(two.iter().map(|s| s.named()).collect::<Vec<_>>(), ["P-0001 A6", "P-0002 B1"]);

    // And nothing is left behind in the bag it used to travel in.
    assert!(doc.items.iter().all(|i| !i.details.contains_key("From")), "the old text key is gone");
}
