#!/usr/bin/env python3
"""Write the three bindings' types from schema/forms.json.

Run it from the repository root:

    python3 tools/generate.py           # write the files
    python3 tools/generate.py --check   # say whether they are current, change nothing

What it writes is committed, and CI runs --check, so a schema edited without regenerating fails
there rather than drifting quietly. That is the whole point: three hand-written bindings drifted
once already, over whether a dropdown with no `open` setting takes a typed value, and nothing in
the file said which was right.

It writes types, defaults and round-trip only. What a field is called, what goes before a value,
and the line-per-field form the vectors check are hand-written beside the generated file in each
language, because each says them in its own idiom. Answer and Answers are hand-written for the
reason given in the schema.

No dependencies beyond the standard library, so it runs wherever Python does and nothing in the
Rust, Python or .NET build needs it.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCHEMA = ROOT / "schema" / "forms.json"

# Where each binding's generated half goes. The hand-written half sits beside it.
TARGETS = {
    "rust": ROOT / "rust" / "src" / "forms" / "generated.rs",
    "python": ROOT / "python" / "labdomain" / "forms_generated.py",
    "dotnet": ROOT / "dotnet" / "LabDomain" / "Forms.Generated.cs",
}

WARNING = "Written by tools/generate.py from schema/forms.json. Do not edit; edit the schema."


# ---------------------------------------------------------------- the schema


def load() -> dict:
    schema = json.loads(SCHEMA.read_text())
    enums = {e["name"] for e in schema["enums"]}
    for t in schema["types"]:
        for f in t["fields"]:
            kind = f["type"]
            if not (kind in ("text", "text?", "flag", "count", "count?") or kind in enums or (kind.startswith("[") and kind.endswith("]"))):
                raise SystemExit(f"schema: {t['name']}.{f['name']} has unknown type {kind!r}")
    return schema


def listed(kind: str) -> str | None:
    """`[Choice]` -> `Choice`."""
    return kind[1:-1] if kind.startswith("[") and kind.endswith("]") else None


def enum_of(schema: dict, name: str) -> dict | None:
    return next((e for e in schema["enums"] if e["name"] == name), None)


def about_of(thing: dict) -> list[str]:
    said = thing.get("about", [])
    return [said] if isinstance(said, str) else list(said)


def camel(name: str) -> str:
    """`before_detail` -> `BeforeDetail`."""
    return "".join(part[:1].upper() + part[1:] for part in name.split("_"))


# ------------------------------------------------------------------ the Rust


def rust(schema: dict) -> str:
    out: list[str] = [f"//! {WARNING}", "//!", "//! The hand-written half of this module is in mod.rs.", ""]
    out += ["use serde::{Deserialize, Serialize};", ""]

    # Only the enums that some optional field skips on need the `is_<default>` test. Emitting one
    # for the rest leaves a method nothing calls, which clippy rejects on the strictest runner.
    skipped_on = {f["type"] for t in schema["types"] for f in t["fields"] if not f.get("required")}

    for e in schema["enums"]:
        for line in about_of(e):
            out.append(f"/// {line}".rstrip())
        out += [
            "#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize, Default)]",
            '#[serde(rename_all = "lowercase")]',
            f"pub enum {e['name']} {{",
        ]
        for v in e["values"]:
            if v.get("about"):
                out.append(f"    /// {v['about']}")
            if v["json"] == e["default"]:
                out.append("    #[default]")
            out.append(f"    {v['name']},")
        out += ["}", ""]
        if e["name"] in skipped_on:
            # A `skip_serializing_if` for the default, so a sheet stays quiet about what it leaves alone.
            default_name = next(v["name"] for v in e["values"] if v["json"] == e["default"])
            out += [
                f"impl {e['name']} {{",
                f"    pub(crate) fn is_{e['default']}(&self) -> bool {{",
                f"        matches!(self, {e['name']}::{default_name})",
                "    }",
                "}",
                "",
            ]

    for t in schema["types"]:
        for line in about_of(t):
            out.append(f"/// {line}".rstrip())
        derive = "Debug, Clone, PartialEq, Serialize, Deserialize"
        # Field's Default is written out below, because `open` starts true.
        if not any(f.get("default") is True for f in t["fields"]):
            derive += ", Default"
        out += [f"#[derive({derive})]", f"pub struct {t['name']} {{"]
        for f in t["fields"]:
            if f.get("about"):
                out.append(f"    /// {f['about']}")
            out += ["    " + line for line in rust_attrs(schema, f)]
            out.append(f"    pub {rust_name(f)}: {rust_type(schema, f)},")
        out += ["}", ""]

    out += rust_written_default(schema)
    out += ["fn yes() -> bool {", "    true", "}", "fn is_yes(b: &bool) -> bool {", "    *b", "}", "fn is_no(b: &bool) -> bool {", "    !*b", "}", ""]
    return "\n".join(out)


def rust_name(f: dict) -> str:
    return f["name"] + "_" if f["name"] in ("type", "match", "ref", "move") else f["name"]


def rust_type(schema: dict, f: dict) -> str:
    kind = f["type"]
    if kind == "text":
        return "String"
    if kind == "text?":
        return "Option<String>"
    if kind == "flag":
        return "bool"
    if kind == "count":
        return "u32"
    if kind == "count?":
        return "Option<u32>"
    if inner := listed(kind):
        return f"Vec<{inner}>"
    return kind


def rust_attrs(schema: dict, f: dict) -> list[str]:
    """What serde needs so an unset field is left out and a missing one is filled in."""
    if f.get("required"):
        return []
    kind = f["type"]
    if kind == "text":
        return ['#[serde(default, skip_serializing_if = "String::is_empty")]']
    if kind in ("text?", "count?"):
        return ['#[serde(default, skip_serializing_if = "Option::is_none")]']
    if kind == "flag":
        if f.get("default") is True:
            return ['#[serde(default = "yes", skip_serializing_if = "is_yes")]']
        return ['#[serde(default, skip_serializing_if = "is_no")]']
    if listed(kind):
        return ['#[serde(default, skip_serializing_if = "Vec::is_empty")]']
    if e := enum_of(schema, kind):
        return [f'#[serde(default, skip_serializing_if = "{kind}::is_{e["default"]}")]']
    return ["#[serde(default)]"]


def rust_written_default(schema: dict) -> list[str]:
    """Default written out for any type with a field that does not start empty."""
    out: list[str] = []
    for t in schema["types"]:
        odd = [f for f in t["fields"] if f.get("default") is True]
        if not odd:
            continue
        named = ", ".join(f"`{f['name']}`" for f in odd)
        out += [
            f"/// Written out rather than derived, because {named} starts true.",
            "///",
            "/// A derived `Default` would give it `false`, while a field read from a file that does not",
            "/// mention it gets `true` -- so the same field would mean two things depending on whether it",
            "/// was built or loaded. A test says so.",
            f"impl Default for {t['name']} {{",
            "    fn default() -> Self {",
            "        Self {",
        ]
        for f in t["fields"]:
            out.append(f"            {rust_name(f)}: {rust_empty(schema, f)},")
        out += ["        }", "    }", "}", ""]
    return out


def rust_empty(schema: dict, f: dict) -> str:
    if f.get("default") is True:
        return "true"
    kind = f["type"]
    return {
        "text": "String::new()",
        "text?": "None",
        "flag": "false",
        "count": "0",
        "count?": "None",
    }.get(kind) or ("vec![]" if listed(kind) else f"{kind}::default()")


# ---------------------------------------------------------------- the Python


def python(schema: dict) -> str:
    out = [
        f'"""{WARNING}',
        "",
        "The hand-written half of this binding is in forms.py, which imports these tables.",
        "",
        "Documents here are plain dictionaries, as they are everywhere in this binding, so a type is",
        "its table of what each setting means when the document leaves it out. That table is the",
        'reason this file exists: see the note in schema/forms.json.',
        '"""',
        "",
        "from __future__ import annotations",
        "",
        "from typing import Any",
        "",
    ]

    for e in schema["enums"]:
        values = ", ".join(json.dumps(v["json"]) for v in e["values"])
        out += [
            f"#: What a {e['name'].lower()} may be. The first is what it means unset.",
            f"{e['name'].upper()}_VALUES: tuple[str, ...] = ({values}{',' if len(e['values']) == 1 else ''})",
            "",
        ]

    for t in schema["types"]:
        unset = {}
        for f in t["fields"]:
            # A required enum still belongs here. `kind` must be present on the wire, but code that
            # builds a field without one means the enum's own default -- which is what Rust's
            # written-out Default does too. Required strings have no such default and stay out.
            if f.get("required") and not enum_of(schema, f["type"]):
                continue
            unset[f["name"]] = python_empty(schema, f)
        out += [f"#: What a {t['name'].lower()} means where it says nothing."]
        out.append(f"UNSAID_{t['name'].upper()}: dict[str, Any] = {{")
        for key, value in unset.items():
            out.append(f"    {json.dumps(key)}: {value},")
        out += ["}", ""]

    out += [
        "#: Every type's table, by the name the schema gives the type.",
        "UNSAID_BY_TYPE: dict[str, dict[str, Any]] = {",
    ]
    for t in schema["types"]:
        out.append(f"    {json.dumps(t['name'])}: UNSAID_{t['name'].upper()},")
    out += ["}", ""]
    return "\n".join(out)


def python_empty(schema: dict, f: dict) -> str:
    if f.get("default") is True:
        return "True"
    kind = f["type"]
    if kind == "text":
        return '""'
    if kind in ("text?", "count?"):
        return "None"
    if kind == "flag":
        return "False"
    if kind == "count":
        return "0"
    if listed(kind):
        return "[]"
    e = enum_of(schema, kind)
    return json.dumps(e["default"]) if e else "None"


# ------------------------------------------------------------------- the C#


def dotnet(schema: dict) -> str:
    out = [
        f"// {WARNING}",
        "//",
        "// Every class here is partial; the hand-written half is in Forms.cs.",
        "",
        "// Roslyn treats a file named *.Generated.cs as auto-generated and will not infer the project's",
        "// nullable setting for it, so it is stated here.",
        "#nullable enable",
        "",
        "using System.Text.Json;",
        "using System.Text.Json.Serialization;",
        "",
        "namespace LabDomain;",
        "",
    ]

    for e in schema["enums"]:
        name = {"Kind": "FieldKinds", "Each": "Multiplicity"}.get(e["name"], e["name"] + "s")
        out += ["/// <summary>" + " ".join(about_of(e)[:1]) + "</summary>", f"public static class {name}", "{"]
        for v in e["values"]:
            if v.get("about"):
                out.append(f"    /// <summary>{v['about']}</summary>")
            out.append(f'    public const string {v["name"]} = {json.dumps(v["json"])};')
        out += ["}", ""]

    for t in schema["types"]:
        out += ["/// <summary>" + " ".join(about_of(t)[:1]) + "</summary>", f"public sealed partial class {t['name']}", "{"]
        out += [
            "    /// <summary>A setting this version has never heard of, kept so that it is handed back rather than dropped.</summary>",
            "    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }",
            "",
        ]
        for f in t["fields"]:
            if f.get("about"):
                out.append(f"    /// <summary>{f['about'].replace('`', '')}</summary>")
            out.append(f"    [JsonPropertyName({json.dumps(f['name'])})] public {dotnet_type(schema, f)} {f.get('cs') or camel(f['name'])} {{ get; set; }}{dotnet_init(schema, f)}")
        out += ["}", ""]
    return "\n".join(out)


def dotnet_type(schema: dict, f: dict) -> str:
    kind = f["type"]
    if kind == "text":
        return "string"
    if kind == "text?":
        return "string?"
    if kind == "flag":
        return "bool"
    if kind == "count":
        return "uint"
    if kind == "count?":
        return "int?"
    if inner := listed(kind):
        return f"List<{inner}>"
    return "string"  # an enum is a string here, with its values in a static class


def dotnet_init(schema: dict, f: dict) -> str:
    kind = f["type"]
    if f.get("default") is True:
        return " = true;"
    if kind == "text":
        return ' = "";'
    if listed(kind):
        return " = [];";
    if e := enum_of(schema, kind):
        name = {"Kind": "FieldKinds", "Each": "Multiplicity"}.get(e["name"], e["name"] + "s")
        default = next(v["name"] for v in e["values"] if v["json"] == e["default"])
        return f" = {name}.{default};"
    return ""  # a nullable needs no initializer; the property already ends in `}`


# ------------------------------------------------------------------- running


def main() -> int:
    schema = load()
    written = {"rust": rust(schema), "python": python(schema), "dotnet": dotnet(schema)}
    check = "--check" in sys.argv

    stale = []
    for which, text in written.items():
        path = TARGETS[which]
        text = text.rstrip("\n") + "\n"
        if check:
            if not path.exists() or path.read_text() != text:
                stale.append(path.relative_to(ROOT))
            continue
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text)
        print(f"  wrote {path.relative_to(ROOT)}")

    if check:
        if stale:
            print("These do not match schema/forms.json:", file=sys.stderr)
            for path in stale:
                print(f"  {path}", file=sys.stderr)
            print("\nRun `python3 tools/generate.py` and commit what it writes.", file=sys.stderr)
            return 1
        print("  the bindings match the schema")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
