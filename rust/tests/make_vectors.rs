//! `cargo test --test make_vectors -- --ignored` writes test-vectors/*.txt from the .json files.
#[test]
#[ignore]
fn write() {
    let forms = format!("{}/../test-vectors/forms", env!("CARGO_MANIFEST_DIR"));
    let sheet: labdomain::forms::Sheet = serde_json::from_str(&std::fs::read_to_string(format!("{forms}.json")).unwrap()).unwrap();
    std::fs::write(format!("{forms}.lines"), sheet.as_lines()).unwrap();
    for name in ["slides", "tubes"] {
        let path = format!("{}/../test-vectors/{name}", env!("CARGO_MANIFEST_DIR"));
        let doc: labdomain::Doc = serde_json::from_str(&std::fs::read_to_string(format!("{path}.json")).unwrap()).unwrap();
        std::fs::write(format!("{path}.txt"), doc.code()).unwrap();
    }
}
