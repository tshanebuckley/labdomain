//! What a program asks a person, so that a form written in one is rendered by another.
//!
//! labtrack and LabelForge each invented this, separately and almost identically — seven settings
//! arrived at the same names in both. This is that model, in one place, as the union of the two:
//! each difference was something the other was going to want. labtrack had dates, units and nested
//! records; LabelForge had a condition that multiplies a batch, which is what printing a strip of
//! labels is.
//!
//! Every binding renders every kind. There is no list of what a reader may decline, so a form that
//! opens in one program opens in all of them.
//!
//! The types, their defaults and what they write come from `schema/forms.json` by way of
//! `tools/generate.py`, and live in `generated.rs`. What is here is what the generator deliberately
//! does not write: what a field is called, what goes before a value, the line-per-field form the
//! test vectors check, and an answer — which is a string, a number, or a list of further answers,
//! with no field list of its own to drift.

mod generated;

pub use generated::*;

use serde::{Deserialize, Serialize};
use std::collections::BTreeMap;

/// What somebody filled in: the key of each field, and what they said.
pub type Answers = BTreeMap<String, Answer>;

/// One answer.
///
/// A key a program does not know is kept and handed on, so that an older program does not quietly
/// drop what a newer one recorded.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(untagged)]
pub enum Answer {
    Said(String),
    Counted(f64),
    /// `items`: a record each.
    Each(Vec<Answers>),
}

impl Field {
    /// What to call it on screen: what people call it, else the key tidied into words.
    pub fn naming(&self) -> String {
        match &self.label {
            Some(l) => l.clone(),
            None => {
                let mut words = self.key.replace(['_', '-'], " ");
                if let Some(first) = words.get_mut(0..1) {
                    first.make_ascii_uppercase();
                }
                words
            }
        }
    }

    /// What goes before a value: in full where there is room, else the short form.
    pub fn before(&self, detail: bool) -> &str {
        match detail {
            true => self.before_detail.as_deref().or(self.before.as_deref()).unwrap_or_default(),
            false => self.before.as_deref().unwrap_or_default(),
        }
    }
}

impl Sheet {
    /// What every binding must say about this sheet, a line per field.
    ///
    /// The test vector: `<condition>.<key>  <kind>  <what it is called>  <before>  <before in full>
    /// <open>  <needed>`. Agreeing on the parse is not enough — two bindings can read the same file
    /// and still disagree about what a field is called or whether a dropdown takes a typed value,
    /// which is exactly how `open` went wrong here once already.
    pub fn as_lines(&self) -> String {
        let mut out = String::new();
        for c in &self.conditions {
            out.push_str(&format!("{} {} {}\n", c.id, c.name, if c.each == Each::Every { "every" } else { "batch" }));
            for f in &c.fields {
                out.push_str(&format!(
                    "  {}.{}\t{}\t{}\t{}\t{}\t{}\t{}\n",
                    c.id,
                    f.key,
                    serde_json::to_string(&f.kind).unwrap_or_default().trim_matches('"'),
                    f.naming(),
                    match f.before(false) {
                        "" => "-",
                        b => b,
                    },
                    match f.before(true) {
                        "" => "-",
                        b => b,
                    },
                    f.open,
                    f.needed,
                ));
            }
        }
        out
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// A field built in code and the same field read from a file mean the same thing.
    ///
    /// They did not: a derived Default gave `open` false while a file that does not mention it
    /// means true, so whether a dropdown let somebody type their own value depended on how the
    /// field had arrived. The generator now writes that Default out for the same reason.
    #[test]
    fn a_field_built_and_a_field_read_agree() {
        let built = Field { key: "buffer".into(), kind: Kind::Dropdown, ..Default::default() };
        let read: Field = serde_json::from_str(r#"{"key":"buffer","kind":"dropdown"}"#).unwrap();
        assert_eq!(built, read);
        assert!(read.open, "a dropdown takes a typed value unless it says otherwise");
    }

    #[test]
    fn a_field_with_nothing_set_writes_almost_nothing() {
        let f = Field { key: "microscope".into(), kind: Kind::Text, ..Default::default() };
        let json = serde_json::to_string(&f).unwrap();
        assert_eq!(json, r#"{"key":"microscope","kind":"text"}"#, "what is unset is left out");
    }

    #[test]
    fn what_a_field_is_called_falls_back_to_its_key() {
        let f = Field { key: "plate_reader".into(), ..Default::default() };
        assert_eq!(f.naming(), "Plate reader");
        let named = Field { label: Some("Reader".into()), ..f.clone() };
        assert_eq!(named.naming(), "Reader");
    }

    #[test]
    fn a_prefix_in_full_falls_back_to_the_short_one() {
        let f = Field { before: Some("d".into()), ..Default::default() };
        assert_eq!((f.before(false), f.before(true)), ("d", "d"));
        let both = Field { before_detail: Some("day ".into()), ..f };
        assert_eq!((both.before(false), both.before(true)), ("d", "day "));
    }

    #[test]
    fn an_answer_a_reader_does_not_know_is_kept() {
        // A form that asks two things, filled in by a newer program that asked three.
        let newer = r#"{"microscope": "Zeiss LSM 980", "objective": 40, "stains": [{"name": "DAPI"}]}"#;
        let answers: Answers = serde_json::from_str(newer).unwrap();
        assert_eq!(answers.len(), 3);
        assert_eq!(answers["objective"], Answer::Counted(40.0));
        assert_eq!(answers["stains"], Answer::Each(vec![[("name".to_string(), Answer::Said("DAPI".into()))].into()]));
        // And it goes back out as it came in.
        let back: Answers = serde_json::from_str(&serde_json::to_string(&answers).unwrap()).unwrap();
        assert_eq!(back, answers);
    }

    #[test]
    fn a_condition_that_multiplies_a_batch_says_so_and_one_that_does_not_stays_quiet() {
        let plain = Condition { id: "medium".into(), name: "Medium".into(), ..Default::default() };
        assert_eq!(serde_json::to_string(&plain).unwrap(), r#"{"id":"medium","name":"Medium"}"#);
        let each = Condition { each: Each::Every, ..plain };
        assert!(serde_json::to_string(&each).unwrap().contains(r#""each":"every""#));
    }
}
