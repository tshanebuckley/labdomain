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

## What was settled

**JSON is the contract; labtrack goes on reading YAML.** A form written in one application has to
open in the other, which takes one file format and not only one model. JSON is canonical: the .NET
side parses it already, the test vectors are in it, and it is what every document here is. labtrack
keeps reading its YAML modules as a way of writing one by hand and converts on load, so a lab does
not lose a format that is pleasant to edit. Two readers there, one of them canonical.

**Every binding renders every kind.** Any form opens anywhere, with no table of what an application
may decline and no form that fails to open on a phone. The cost is real and falls on .NET, which
must learn dates, nested records and fields with units. It is the stronger guarantee and the one
that makes a shared form worth having.

**The event log stays labtrack's.** iris and LabelForge record no events. What the log produces —
nodes, tracks, exposures — is shared; how it got there is not, and making it a contract would turn
every change in how labtrack records something into a change across three bindings.

## How it is being done

Move first, rebuild after. Today's types come here as they are, both applications are made to
consume them, and the medium model is built on top afterwards. Two migrations rather than one, each
smaller, and the contract is working sooner — which is worth more than the tidiness of doing it in a
single pass.

## The schema is the source now

Written after the three bindings agreed on `test-vectors/forms.lines`, because agreeing once is not
the same as staying agreed.

`schema/forms.json` describes the vocabulary; `tools/generate.py` writes the types, their defaults
and their serialization into each binding; the output is committed and CI runs `--check`, which
fails if the schema moved without the bindings following. No dependency beyond the standard library,
nothing new in any of the three builds.

What the generator does not write, and why: what a field is called, what goes before a value, and
`as_lines`. Those are three sentences of per-language idiom each, and generating them would retire
the vectors from the only job they do — holding three independent implementations to the same
answer. Generating both sides of a check makes the check agree with itself. Answer stays
hand-written for a different reason: a string, a number, or a list of further answers, with no
fields of its own, so there is nothing there to drift.

Checked by breaking it on purpose. With `open` flipped to false in the schema and nothing else
touched, `--check` names all three files; regenerated from the bad schema, the vector fails in Rust,
in Python and in .NET. A check that cannot fail is worse than no check.

Protobuf was considered for this and rejected: proto3 cannot express a custom default, so `open`
would have gone back to being a hand-applied convention in three places, which is the defect this
is here to prevent. gRPC itself answers a question these programs do not ask — they exchange files,
QR codes and repositories. Protobuf may still earn a place as the QR payload encoding, which is a
transport question and separable from this one.


## The names are the lab's own now

The vocabulary above was written with new names for everything -- `open`, `needed`, `longest`,
`before`, `of`, `start`. That was a mistake, and this records it rather than quietly fixing it.

The argument for lifting this model into the contract was that labtrack and LabelForge had arrived
at it separately and almost identically. They had. They also agreed on the *spelling*: `allowCustom`,
`maxLength`, `detailPrefix` and the rest appear verbatim in both codebases, and in the twenty
`conditions/*.json` files the two repos already carry. Renaming all of it kept the agreement about
what the settings mean and threw away the agreement about what they are called, which was the part
that made every file in every lab already a document of the contract.

So the schema now uses those names, and a lab's existing files need no conversion.

Three things turned up while making the change, each of which would have broken the migration:

**A condition with no fields could not be expressed at all.** Of the twenty files, six have no
`fields` and carry their whole question at the top level -- `input`, `options`, `allowCustom`,
`maxLength`, `prefix`, `default`. `organoid_age` is one. The earlier vocabulary had a `Condition`
with six settings and none of those, so labtrack migrating onto it would simply have failed to load
them. Fourteen settings were missing in total; `placeholder` was the only one missing at field level.

**Options are written as bare strings.** `"options": ["SOX2", "PAX6"]` is how almost every real file
writes them, with the `{value, short}` form reserved for labels too narrow for the whole word.
LabelForge has a converter for this and labtrack a custom deserializer; the contract had neither, so
it could not read its own test fixtures once they came from real files. It reads both now and writes
back the form it was given, because rewriting every option into an object on first save would churn
every file in the repository.

**Rust dropped unknown settings.** .NET kept them in `JsonExtensionData` and Python kept them because
its documents are dictionaries, but the Rust binding silently discarded any key it did not know --
so the same file round-tripped through .NET kept a newer program's settings and through Rust lost
them, with nothing to say which was right. No vector covered it, which is exactly how it went unseen:
the vectors only compared files whose keys were all known. There is a vector for it now.

The test vector is no longer written by hand. It is built from the lab's own `medium.json`,
`agent.json` and `organoid_age.json`, so what the bindings are held to is the real format rather
than a transcription of it. `as_lines` gained a line for a condition that asks one question, because
without one a third of a lab's conditions passed through the check unexamined.
