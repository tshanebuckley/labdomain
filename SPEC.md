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

## Forms

What a program asks a person, so that a form written in one is rendered by another. A form is a
document like any other here: `lab`, `from`, and `kind` of `conditions`, with `conditions` in place
of `items`.

Three programs read this vocabulary, and the types each one declares are written from
`schema/forms.json` by `tools/generate.py`: `rust/src/forms/generated.rs`,
`python/labdomain/forms_generated.py` and `dotnet/LabDomain/Forms.Generated.cs`. Those files are
committed, and the build fails if they do not match the schema, so a change to the contract reaches
all three or it reaches none.

The generator writes the fields, what each means when it is left out, and what goes on the wire. It
does not write what a field is called, what goes before a value, or the line-per-field form the test
vectors check: each binding says those in its own idiom, and the vectors are what hold them to the
same answer. It does not write an answer either, which is a string, a number, or a list of further
answers, and so has no field list to drift.

Every reader renders every kind. There is no table of what a binding may decline: a form that opens
in one program opens in all of them.

### A condition

| Field | |
| --- | --- |
| `id` | what programs call it: `medium`. Unique. |
| `name` | what people call it: `Medium` |
| `about` | a sentence for whoever fills it in |
| `each` | `batch` (one value for the lot) or `every` (a value each, which multiplies a batch of labels). Default `batch`. |
| `fields` | what it asks. A condition with none asks one unnamed question, described by the condition itself. |
| `since` | the version of this condition's own shape, counting from 1 |

### A field

| Field | |
| --- | --- |
| `key` | what programs call it: `microscope`. Unique within its condition. |
| `label` | what people call it. Left out: the key, tidied. |
| `kind` | `text`, `dropdown`, `number`, `date` or `items` |
| `about` | the grey line under it |
| `options` | for a dropdown: `[{"value": "RIPA", "short": "R"}]`. `short` is for a label with no room. |
| `open` | may a value be typed that is not among the options? Default true. |
| `needed` | must it be answered? Default false. |
| `longest` | the most characters allowed |
| `before` | printed before the value on a label: `d` makes `d45` |
| `before_detail` | printed before it in full, in a QR code: `day ` makes `day 45`. Left out: `before`. |
| `label_detail` | what people call it where there is room for more |
| `units` | what the number is in: the same shape as `options` |
| `unit_apart` | what goes between a number and its unit. Default empty. |
| `once` | must each value differ from the others? |
| `of` | `items`: the id of the condition each record follows |
| `fewest`, `most` | `items`: how many records are allowed |
| `start` | what it starts as. A date may say `today`. |

### Answers

What was filled in: an object of `key` to value. A value is a string, a number, or — for `items` —
an array of answers. A key that is not in the form is kept and handed on unchanged, so that an
older program does not quietly drop what a newer one recorded.
