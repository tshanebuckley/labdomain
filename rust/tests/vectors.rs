//! The files in test-vectors/, which every version of labdomain reads alike, and splitting.

use labdomain::*;
use std::path::PathBuf;

fn vectors() -> Vec<(String, String, serde_json::Value)> {
    let dir = PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("../test-vectors");
    let mut out = vec![];
    for f in std::fs::read_dir(dir).expect("run this from the labdomain repository").flatten().map(|f| f.path()) {
        if f.extension().is_some_and(|e| e == "json") {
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
