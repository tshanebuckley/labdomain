//! Written by tools/generate.py from schema/forms.json. Do not edit; edit the schema.
//!
//! The hand-written half of this module is in mod.rs.

use serde::{Deserialize, Serialize};

/// Whether one answer covers everything being made, or each thing gets its own.
///
/// `Every` is what multiplies a batch: six wells and four treatments is twenty-four labels.
/// labtrack had no word for this and LabelForge could not do without it.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize, Default)]
#[serde(rename_all = "lowercase")]
pub enum Each {
    #[default]
    Batch,
    Every,
}

impl Each {
    pub(crate) fn is_batch(&self) -> bool {
        matches!(self, Each::Batch)
    }
}

/// What a field asks for.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize, Default)]
#[serde(rename_all = "lowercase")]
pub enum Kind {
    #[default]
    Text,
    Dropdown,
    Number,
    Date,
    /// Several records, each following another condition.
    Items,
}

/// Something a lab records about what it is working with: a medium, a stain, an age.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize, Default)]
pub struct Condition {
    /// What programs call it: `medium`.
    pub id: String,
    /// What people call it.
    pub name: String,
    /// A sentence for whoever fills it in.
    #[serde(default, skip_serializing_if = "String::is_empty")]
    pub about: String,
    /// One value for a whole batch, or a value each.
    #[serde(default, skip_serializing_if = "Each::is_batch")]
    pub each: Each,
    /// What it asks. Empty: it asks one unnamed question, which the condition itself describes.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub fields: Vec<Field>,
    /// The version of this condition's own shape, counting from 1.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub since: Option<u32>,
}

/// One question.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Field {
    /// What programs call it: `microscope`.
    pub key: String,
    /// What people call it. Unset: the key, tidied.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub label: Option<String>,
    pub kind: Kind,
    /// The grey line under it.
    #[serde(default, skip_serializing_if = "String::is_empty")]
    pub about: String,
    /// For a dropdown: what there is to pick.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub options: Vec<Choice>,
    /// May a value be typed that is not among the options?
    #[serde(default = "yes", skip_serializing_if = "is_yes")]
    pub open: bool,
    /// Must it be answered?
    #[serde(default, skip_serializing_if = "is_no")]
    pub needed: bool,
    /// The most characters allowed.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub longest: Option<u32>,
    /// Printed before the value on a label: `d` makes `d45`.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub before: Option<String>,
    /// Printed before it where there is room, as in a QR code. Unset: whatever `before` is.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub before_detail: Option<String>,
    /// What people call it where there is room for more.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub label_detail: Option<String>,
    /// What the number is in.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub units: Vec<Choice>,
    /// What goes between a number and its unit.
    #[serde(default, skip_serializing_if = "String::is_empty")]
    pub unit_apart: String,
    /// Must each value differ from the others?
    #[serde(default, skip_serializing_if = "is_no")]
    pub once: bool,
    /// `items`: the condition each record follows.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub of: Option<String>,
    /// `items`: how many records are allowed.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub fewest: Option<u32>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub most: Option<u32>,
    /// What it starts as. A date may say `today`.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub start: Option<String>,
}

/// One of the things there is to pick.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize, Default)]
pub struct Choice {
    pub value: String,
    /// For a label with no room for the whole of it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub short: Option<String>,
}

/// A file of conditions: what one program asks, for another to render.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize, Default)]
pub struct Sheet {
    /// The version of this vocabulary. A reader refuses a higher one.
    pub lab: u32,
    /// What it asks for: `conditions`.
    pub kind: String,
    /// The program that wrote it.
    #[serde(default, skip_serializing_if = "String::is_empty")]
    pub from: String,
    /// For people.
    #[serde(default, skip_serializing_if = "String::is_empty")]
    pub name: String,
    pub conditions: Vec<Condition>,
}

/// Written out rather than derived, because `open` starts true.
///
/// A derived `Default` would give it `false`, while a field read from a file that does not
/// mention it gets `true` -- so the same field would mean two things depending on whether it
/// was built or loaded. A test says so.
impl Default for Field {
    fn default() -> Self {
        Self {
            key: String::new(),
            label: None,
            kind: Kind::default(),
            about: String::new(),
            options: vec![],
            open: true,
            needed: false,
            longest: None,
            before: None,
            before_detail: None,
            label_detail: None,
            units: vec![],
            unit_apart: String::new(),
            once: false,
            of: None,
            fewest: None,
            most: None,
            start: None,
        }
    }
}

fn yes() -> bool {
    true
}
fn is_yes(b: &bool) -> bool {
    *b
}
fn is_no(b: &bool) -> bool {
    !*b
}
