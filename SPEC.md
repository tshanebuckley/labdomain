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
| `count` | how many are in it (organoids) |
| `exposures` | what it was exposed to, in order: see below |
| `stains` | how it is stained: exposures too, of a staining condition (`panel`) |
| `place` | where it is: `{"unit": "FRZ-1", "name": "Tall freezer", "temperature": -80, "box": "HSV 4", "position": "A1"}`, °C |
| `details` | anything else, by name: `{"Volume": "200 µL"}` |

An **exposure** is `{"condition": "virus_infection", "record": {...}, "text": "...", "from": when, "until": when}`. `condition` is the id of
a [LabelForge](https://github.com/tshanebuckley/LabelForge) condition and `record` its values as LabelForge stores them: text by
field, a number's unit under `<field>_unit`, lists of records. `text` says it in words, for a reader without that condition.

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

## 4. What it does not do

A code on a screen can be read by anyone who sees it: nothing here is encrypted. For a private link between a phone and a computer there is
[lablink](https://github.com/tshanebuckley/lablink); a labdomain document can go over it as a message like any other text.
