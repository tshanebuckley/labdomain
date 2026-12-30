# Forms, as a shared contract

A proposal, not yet built. labdomain exists so that labtrack, LabelForge and iris agree on what
things are. Today it agrees on what moves *between* them — entries, pushes, documents, labels — and
not on what they are asking people. Each application has invented its own idea of a form, and the
consequence is that neither can render the other's.

## What is actually there now

Both applications already describe the same thing, under names that mostly match. This was not
planned; they arrived at it separately, which is the clearest argument that it belongs in one place.

| | labtrack `Field` | LabelForge `ConditionDef` |
| --- | --- | --- |
| the same, named the same | `options`, `allow_custom`, `required`, `max_length`, `prefix`, `detail_prefix`, `default` | the same seven |
| the same, named differently | `key`, `label`, `kind` | `Id`, `Name`, `Input` |
| only labtrack | `units`, `unit_separator`, `unique`, `min_items` / `max_items`, `detail_label`, `placeholder`, and the `date` and `items` kinds | |
| only LabelForge | | `Kind` (`set` multiplies a batch, `single` does not), `SchemaVersion`, `Extra` (keeps settings a newer version wrote) |
| where it lives | YAML, `library/modules/` | JSON, `conditions/` |

Both define a condition called `medium`. Neither can read the other's.

`Exposure` is worse than duplicated: it is defined in labdomain *and* in labtrack, and labtrack
converts one to the other on the way out. A contract that is translated at the boundary is not
doing its job.

## What goes in

**The form vocabulary.** `Field`, `FieldKind`, `Choice`, `Condition`. The union of what the two
already have, because each of the differences is something the other will want: LabelForge will
want dates and nested records; labtrack has no notion of a condition that multiplies a batch, which
is exactly what printing a strip of labels needs.

**The answers.** labtrack's `Record` and LabelForge's `FieldValues` are the same idea. One of them.

**`Exposure`**, once, so nothing is translated at the boundary.

**State**, so the two can hand work to each other: `Node` and `Track`, which is where a vessel, what
came of it, and when, are described.

**Quantities and units**, which nothing has yet. Conditions are becoming medium plus what went into
it, and that needs amounts: whole numbers of a small base unit, a closed set of quantity kinds, and
concentrations that carry what kind they are. Built here from the start rather than built in
labtrack and moved later.

## What stays out

An application's own working state. labtrack's event log is labtrack's: iris and LabelForge do not
record events, and a log that had to be a contract would make every change to how labtrack records
something a change to three bindings. What the log *produces* — nodes, tracks, exposures — is
shared; how it got there is not.

## Two things to settle

**One format on disk, or one model with two spellings.** The model being shared is not enough for a
form written in one application to open in the other: that needs one file format too. labtrack's
modules are YAML, LabelForge's conditions are JSON. YAML reads better for something people edit by
hand, JSON is what the .NET side already parses and what the test vectors use. If the answer is one
format, one of the two applications has to read something it does not read today.

**What a field means where it cannot be shown.** A `date` on a phone, a nested record on a label
strip. Either every binding must render every kind, or the contract says which kinds an application
may decline and what it does instead. The second is more honest, and it needs writing down rather
than discovering.

## How it would be done

As part of the conditions work, not before it. That work rewrites what a condition is — medium,
additions, amounts — and touches `Condition`, `Field` and `Exposure` anyway. Moving them here while
rebuilding them is one migration through SPEC.md, three bindings and the test vectors. Moving them
first and changing them after is two.
