//! The bindings must agree about a form, not merely parse it.

/// What every binding says about the shared sheet of conditions matches, line for line.
#[test]
fn the_shared_sheet_reads_the_same_way() {
    let path = format!("{}/../test-vectors/forms", env!("CARGO_MANIFEST_DIR"));
    let sheet: labdomain::forms::Sheet = serde_json::from_str(&std::fs::read_to_string(format!("{path}.json")).unwrap()).unwrap();
    // `.lines`, not `.txt`: beside a document, a .txt is its QR code, and a sheet of conditions is
    // a file people keep rather than something anybody scans.
    let want = std::fs::read_to_string(format!("{path}.lines")).unwrap();
    assert_eq!(sheet.as_lines(), want, "what this binding makes of the sheet is not what the vector says");
}

/// A sheet goes out as it came in, so nothing is lost by passing through a binding.
#[test]
fn a_sheet_survives_the_trip() {
    let path = format!("{}/../test-vectors/forms.json", env!("CARGO_MANIFEST_DIR"));
    let text = std::fs::read_to_string(path).unwrap();
    let sheet: labdomain::forms::Sheet = serde_json::from_str(&text).unwrap();
    let again: labdomain::forms::Sheet = serde_json::from_str(&serde_json::to_string(&sheet).unwrap()).unwrap();
    assert_eq!(again, sheet);
}
