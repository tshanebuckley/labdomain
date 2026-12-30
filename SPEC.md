# labdomain 1

What the lab's programs mean by a slide, a tube, a stain or a storage place when they hand things to one another, and how that
fits in a QR code. The test vectors decide where this page and the code disagree.

## 1. The document

JSON, UTF-8. A field that is unknown or empty is left out. A reader ignores fields it does not know.

| Field | |
| --- | --- |
| `lab` | the version of this vocabulary: 1. A reader refuses a higher one. |
| `kind` | what it asks for: `labels` (print a label for each item) |
| `from` | the program that made it: `labtrack 0.3.0` |
| `job` | 8 letters and digits, new each time: the parts of one job have the same |
| `name` | for people: `Cortical organoids, HSV-1` |
| `part` | `[1, 3]`: the first of three. Left out: all there is. Each part is a document of its own, with some of the items. |
| `items` | the slides, tubes and so on |

## 2. An item

| Field | |
| --- | --- |
| `what` | `slide`, `coverslip`, `tube` or `block` |
| `code` | what is written on it: `SL-0004`. Unique within the program it is from. |
| `type` | its name there: `RNA lysate` |
| `label` | a person's own words for it |
| `of` | what it is of, by condition: `{"cell_line": "H9", "organoid_type": "Cortical"}` |
| `age_days` | the age when it was collected |
| `collected`, `fixed`, `made` | when; `made`: a slide sectioned, a tube filled |
| `made_from` | what it was made from: a list of sources, see below. Not `from`, which is the program at the top of a document and the start of an exposure below it |
| `count` | how many are in it (organoids) |
| `exposures` | what it was exposed to, in order: see below |
| `stains` | how it is stained: exposures too, of a staining condition (`panel`) |
| `place` | where it is: `{"unit": "FRZ-1", "name": "Tall freezer", "temperature": -80, "box": "HSV 4", "position": "A1"}`, °C |
| `details` | anything else, by name: `{"Volume": "200 µL"}` |

An **exposure** is `{"condition": "virus_infection", "record": {...}, "text": "...", "from": when, "until": when}`. `condition` is the id of
a [LabelForge](https://github.com/tshanebuckley/LabelForge) condition and `record` its values as LabelForge stores them: text by
field, a number's unit under `<field>_unit`, lists of records. `text` says it in words, for a reader without that condition.

A **source** is `{"code": "P-0001", "well": "A5", "taken": 50000}`. `code` is what is written on the thing it came from, and is the only
name two programs share; `well` picks one well of a plate that carries one code; `taken` is how many were taken, where they are counted.
Only `code` is always there. An empty list means nothing was recorded, which is not the same as nothing.

Until this version an item's lineage travelled as a line of text under `details` named `From`: the codes joined with commas, a well joined
to its code with a space. `P-0001 A5` and a code containing a space read alike, and nothing told a reader which it had. That key is gone,
and a reader should not look for it.

**When** is a day, `2026-12-24`, or a day and time on the lab's clock, `2026-12-24T14:30`.

For `virus_infection`, the writer sets the record's `time` and `time_unit` to the time from infection until the item was collected,
if it knows it: under 48 hours in `hours post infection`, else in `days post infection`, both rounded.

## 3. The QR code

    LABDOMAIN1:<data>:

`data` is the document's JSON, compressed (zlib, RFC 1950) and written in base 45 (RFC 9285). Every character is one of a QR code's
alphanumeric set, so the code is about a quarter smaller than with base 64. Base 45 uses spaces: the colon at the end keeps a scanner or
a program that trims text from taking one off. zlib's checksum catches a misread code.

A reader refuses a document of more than 256 KiB.

A code is shown at error correction L: a screen has no scratches. It should have at most 1800 characters (QR version 25, 117 cells a side). A
longer job is split between items into parts. An item that is longer by itself has a part of its own, up to 4296 characters (version 40).

## 4. Sending one over a link

A link that names what it carries is told this:

| | |
| --- | --- |
| kind | `labdomain.document` |
| field | `document`, holding the code of section 3 |

Those two names are part of this vocabulary (`LINK_KIND` and `LINK_FIELD`; `Doc.LinkKind` and `Doc.LinkField` in .NET), not of any
link, and every binding is checked against `test-vectors/link.json`. They are here so that a sender and a receiver agree on them by both
using labdomain, rather than by agreeing anything with each other: neither has to be told what the other calls a document, and neither
labdomain nor the link learns about the other. A link whose field values may be scalars only — lablink's are — is why the document
travels as its code and not as itself.

A receiver lists the kinds it accepts, so a sender offers this one and falls back to whatever else it can send. Nothing obliges a program
to use these names; they are what a program that has nothing better to go on should use.

## 5. What it does not do

A code on a screen can be read by anyone who sees it: nothing here is encrypted. For a private link between a phone and a computer there is
[lablink](https://github.com/tshanebuckley/lablink); a labdomain document can go over it as a message like any other text, under the names
in section 4.

## Repositories

A repository on GitHub holds one of: `modules` (`conditions/`, `vessels/`, `samples/`), `templates` (`templates/` for labels, `graphs/`),
`data` or `labels` (LabelForge's pages). `.labdomain` at its root says which.

### Data

| Path | |
| --- | --- |
| `graphs/<graph>/<computer>.jsonl` | a graph's entries, one JSON object per line, in the file of the computer they were first recorded on |
| `templates/<kind>@<version>.json` | the graph templates they were started with |
| `samples/<prefix>/<code>.json` | what a code stands for now: a list of `{ graph, node, study, item }`, `item` as in a job. More than one when two computers gave the same code |
| `computers/<computer>.json` | `{ tag, name }`: the letters in this computer's codes (`SL-A0004`), so that no two give the same |

An entry has at least `id` and `origin` (the computer), each of letters, digits and dashes. All else is the business of the program that made it.

- **Entries are only added.** To exchange, compare ids: pull those that aren't here, push those that aren't there.
- The same id with other contents: someone changed a file by hand. Refuse it and say which.
- Lines are added at the end of a file; those that are there stay as they are.
- Commit on top of the commit that was read, without force. When that is refused, read again, take in what is new, and push again.
- Whether entries of two computers go together is for the program to check **before** it pushes. labtrack replays the graph; when it doesn't
  hold, a person chooses whose entries stay, and the others are taken back by further entries.
- `samples/` and `computers/` are made from the entries and can be made again. `samples/` answers a scanned label with one small file.

### Modules and templates

These are files that people edit. Remember the hash (git's) that both sides had last. Changed on one side only: it goes to the other. On both: a
person decides. Deleted on one side: it stays on the other, and doesn't come back.

### Calling the Rust library

`labdomain_call(request)` takes and gives JSON. All but the first three take `repo`, and may have `token`, `cache` (a folder), `api` (an address).

| `do` | takes | gives |
| --- | --- | --- |
| `repo_name`, `hash`, `token_page` | `repo`; `text`; `app`, `repo` | a text |
| `info`, `mark` | `mark`: `role` | `{ name, private, branch, role }` |
| `can_save` | | `true`, or an error that says why not |
| `files` | | path to hash |
| `file`, `read` | `path`; `hash` | the text (`file`: null when it isn't there) |
| `save` | `files` (path to text or null), `message`, `seen` (path to hash or null) | path to new hash |
| `look_up` | `code` | the list in `samples/` |

## Conditions

What a program asks a person, so that a condition written in one is rendered by another.

**These are the names a lab's own files already use.** labtrack and LabelForge arrived at this model
separately and almost identically, and they agreed on the spelling too: `allowCustom`, `maxLength`
and `detailPrefix` appear verbatim in both. So this section is camelCase while the rest of this page
is snake_case, deliberately: it describes `conditions/*.json` files that exist in the wild, written
by LabelForge since before this contract did, and renaming them would orphan every lab's modules to
no one's benefit. Every condition file a lab already has is a document of this contract, unchanged.

The types each binding declares are written from `schema/forms.json` by `tools/generate.py` into
`rust/src/forms/generated.rs`, `python/labdomain/forms_generated.py` and
`dotnet/LabDomain/Forms.Generated.cs`. Those are committed, and the build fails if they do not match
the schema, so a change reaches all three bindings or it reaches none.

The generator writes the fields, what each means when it is left out, and what goes on the wire. It
does not write how a choice is read and written, what a field is called, what goes before a value, or
the line-per-question form the test vectors check: each binding says those in its own idiom, and the
vectors are what hold them to the same answer. It does not write an answer either, which is a string,
a number, or a list of further answers, and so has no field list to drift.

Every reader renders every kind. There is no table of what a binding may decline: a condition that
opens in one program opens in all of them.

### A condition

| Field | |
| --- | --- |
| `schemaVersion` | The version of this condition's own shape. Left out: `1`. |
| `id` | What programs call it: `medium`. |
| `name` | What people call it. |
| `description` | A sentence for whoever fills it in. |
| `kind` | Whether each value makes its own labels. |
| `input` | With no fields: how the one value is answered. |
| `options` | With no fields: what there is to pick. |
| `allowCustom` | With no fields: may a value be typed that is not among the options? Left out: `true`. |
| `default` | What it starts as: a list for a set, a string for a single. |
| `maxLength` | With no fields: the most characters allowed. |
| `prefix` | Printed before the value on a label: `d` makes `d45`. |
| `detailPrefix` | Printed before it where there is room, as in a QR code. Unset: whatever prefix is. |
| `required` | Must it be answered? A set needs at least one value. Left out: `true`. |
| `fields` | What it asks. Empty: it asks the one question described above. |
| `format` | How a record prints: `{target}-{color}`. Unset: its values joined by spaces. |
| `detailFormat` | The fuller form used in a QR code. Unset: whatever format is. |
| `joiner` | What goes between records when several print together. Left out: `", "`. |
| `maxItems` | Most values a set may hold. |
| `order` | Where it comes in the list of conditions that can be applied. |
| `replaces` | Applying it ends the one before, as a medium replaces a medium. |

`kind` is `set` (a list of values; every value produces its own labels) or `single`
(one value for the whole batch).

**A condition with no fields asks one question, and describes it itself**: `input`, `options`,
`allowCustom`, `maxLength`, `prefix`, `detailPrefix` and `default` are that question. `organoid_age`
is one, and so is every other single-value condition, which is about a third of what a lab writes.
`input` is `text` (typed, with options as suggestions), `dropdown` (picked, typed only if
`allowCustom`) or `number`.

A setting a reader does not know is kept and handed back, both on a condition and on a field, so that
an older program does not quietly drop what a newer one recorded.

### A field

| Field | |
| --- | --- |
| `key` | What programs call it: `target`. |
| `label` | What people call it. Unset: the key, tidied. |
| `type` | What it asks for. |
| `placeholder` | The grey line under it. |
| `options` | What there is to pick, or suggestions for a text field. |
| `allowCustom` | May a value be typed that is not among the options? Left out: `true`. |
| `required` | Must it be answered? |
| `maxLength` | The most characters allowed. |
| `prefix` | Printed before the value on a label: `1:` makes `1:500`. |
| `detailPrefix` | Printed before it in a QR code. Unset: whatever prefix is. |
| `detailLabel` | How it is tagged in a QR code. Unset: its label. Empty: the value alone. |
| `units` | What the number is in. The first is the default; the chosen one is stored under `<key>_unit`. |
| `unitSeparator` | What goes between a number and its unit. |
| `format` | Dates: how it prints on a label. A QR code always uses yyyy-MM-dd. |
| `unique` | Must each value differ from the others? |
| `condition` | `items`: the id of the condition each record follows. |
| `minItems` | `items`: fewest records allowed. |
| `maxItems` | `items`: most records allowed. |
| `default` | What it starts as. A date may say `today`. |

`type` is `text`, `dropdown`, `number`, `date` or `items`. A field is **not** required unless it says
so, while a condition **is** — the same word, the other way round, at the two levels.

### An option

Written either way: `"SOX2"` on its own, or `{"value": "Vehicle", "short": "Veh"}` where a label has
no room for the whole of it. It goes back out the way it came, a bare string when there is no short
form, because most of a lab's options are written that way and rewriting them all on save would churn
every file the first time a program touched it.

### Answers

What somebody filled in: the key of each field, and what they said. A value is a string, a number, or
— for an `items` field — a list of further answers. A key a program does not know is kept and handed
on.
