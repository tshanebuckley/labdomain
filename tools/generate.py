#!/usr/bin/env python3
"""Write the three bindings' types from schema/forms.json.

Run it from the repository root:

    python3 tools/generate.py           # write the files
    python3 tools/generate.py --check   # say whether they are current, change nothing

What it writes is committed, and CI runs --check, so a schema edited without regenerating fails
there rather than drifting quietly. That is the whole point: three hand-written bindings drifted
once already, over whether a dropdown with no `allowCustom` setting takes a typed value, and nothing
in the file said which was right.

It writes types, defaults and round-trip only. What a field is called, what goes before a value,
and the line-per-field form the vectors check are hand-written beside the generated file in each
language, because each says them in its own idiom. Answers and Answer are hand-written for the
reason given in the schema.

No dependencies beyond the standard library, so it runs wherever Python does and nothing in the
Rust, Python or .NET build needs it.
"""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCHEMA = ROOT / "schema" / "forms.json"

TARGETS = {
    "rust": ROOT / "rust" / "src" / "forms" / "generated.rs",
    "python": ROOT / "python" / "labdomain" / "forms_generated.py",
    "dotnet": ROOT / "dotnet" / "LabDomain" / "Forms.Generated.cs",
}

WARNING = "Written by tools/generate.py from schema/forms.json. Do not edit; edit the schema."

SCALARS = ("text", "text?", "flag", "count", "count?", "int", "any?")


# ---------------------------------------------------------------- the schema


def load() -> dict:
    schema = json.loads(SCHEMA.read_text())
    enums = {e["name"] for e in schema["enums"]}
    known = {t["name"] for t in schema["types"]}
    for t in schema["types"]:
        for f in t["fields"]:
            kind = f["type"]
            inner = listed(kind)
            if inner is not None:
                if inner not in known:
                    raise SystemExit(f"schema: {t['name']}.{f['name']} is a list of unknown {inner!r}")
            elif kind not in SCALARS and kind not in enums:
                raise SystemExit(f"schema: {t['name']}.{f['name']} has unknown type {kind!r}")
            if f.get("required") and "default" in f:
                raise SystemExit(f"schema: {t['name']}.{f['name']} is required and also has a default")
    return schema


def listed(kind: str) -> str | None:
    return kind[1:-1] if kind.startswith("[") and kind.endswith("]") else None


def enum_of(schema: dict, name: str) -> dict | None:
    return next((e for e in schema["enums"] if e["name"] == name), None)


def about_of(thing: dict) -> list[str]:
    said = thing.get("about", [])
    return [said] if isinstance(said, str) else list(said)


def defaulted(f: dict) -> bool:
    """Does this field say what it means when absent, other than the type's own empty value?"""
    return "default" in f


# ------------------------------------------------------------------ the Rust

RUST_TYPES = {
    "text": "String",
    "text?": "Option<String>",
    "flag": "bool",
    "count": "u32",
    "count?": "Option<u32>",
    "int": "i64",
    "any?": "Option<serde_json::Value>",
}

RUST_EMPTY = {
    "text": "String::new()",
    "text?": "None",
    "flag": "false",
    "count": "0",
    "count?": "None",
    "int": "0",
    "any?": "None",
}

RUST_SKIP = {
    "text": "String::is_empty",
    "text?": "Option::is_none",
    "count?": "Option::is_none",
    "any?": "Option::is_none",
    "flag": "is_no",
    "count": "is_zero_u32",
    "int": "is_zero_i64",
}

RUST_KEYWORDS = {"type", "match", "ref", "move", "default", "as", "fn", "impl", "where", "in", "for", "loop"}

#: Keywords in Rust, so these two carry a serde rename back to what the file actually says.
RENAMED = {"type": "kind", "default": "start"}


def snake(name: str) -> str:
    """`maxLength` -> `max_length`. The wire keeps camelCase; `rename_all` bridges the two."""
    return re.sub(r"(?<!^)(?=[A-Z])", "_", name).lower()


def rust_name(f: dict) -> str:
    """`type` and `default` are keywords, so they are renamed and carry an explicit serde name."""
    name = f["name"]
    if name in RENAMED:
        return RENAMED[name]
    out = snake(name)
    return out + "_" if out in RUST_KEYWORDS else out


def rust_type(schema: dict, f: dict) -> str:
    kind = f["type"]
    if inner := listed(kind):
        return f"Vec<{inner}>"
    return RUST_TYPES.get(kind, kind)


def rust_literal(f: dict) -> str:
    value = f["default"]
    if isinstance(value, bool):
        return "true" if value else "false"
    if isinstance(value, str):
        return f'{json.dumps(value)}.to_string()'
    return str(value)


def default_fns(schema: dict) -> list[str]:
    """A pair of functions per field that has a default: what it is, and whether a value equals it."""
    out: list[str] = []
    for t in schema["types"]:
        for f in t["fields"]:
            if not defaulted(f):
                continue
            stem = f"{t['name'].lower()}_{f['name'].lower()}"
            ty = rust_type(schema, f)
            out += [
                f"fn {stem}_default() -> {ty} {{",
                f"    {rust_literal(f)}",
                "}",
                f"fn {stem}_is_default(v: &{ty}) -> bool {{",
                f"    *v == {stem}_default()",
                "}",
                "",
            ]
    return out


def rust_attrs(schema: dict, f: dict) -> list[str]:
    if f.get("required"):
        return []
    kind = f["type"]
    if defaulted(f):
        # Named after the type and field so two fields with the same name and different defaults
        # (a condition is required by default, a field is not) cannot collide.
        stem = f"{f['_type'].lower()}_{f['name'].lower()}"
        return [f'#[serde(default = "{stem}_default", skip_serializing_if = "{stem}_is_default")]']
    if listed(kind):
        return ['#[serde(default, skip_serializing_if = "Vec::is_empty")]']
    if e := enum_of(schema, kind):
        return [f'#[serde(default, skip_serializing_if = "{kind}::is_{e["default"]}")]']
    return [f'#[serde(default, skip_serializing_if = "{RUST_SKIP[kind]}")]']


def rust(schema: dict) -> str:
    out = [f"//! {WARNING}", "//!", "//! The hand-written half of this module is in mod.rs.", ""]
    out += ["use serde::{Deserialize, Serialize};", "use std::collections::BTreeMap;", ""]

    skipped_on = {f["type"] for t in schema["types"] for f in t["fields"] if not f.get("required") and not defaulted(f)}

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
            name = next(v["name"] for v in e["values"] if v["json"] == e["default"])
            out += [
                f"impl {e['name']} {{",
                f"    pub(crate) fn is_{e['default']}(&self) -> bool {{",
                f"        matches!(self, {e['name']}::{name})",
                "    }",
                "}",
                "",
            ]

    for t in schema["types"]:
        for line in about_of(t):
            out.append(f"/// {line}".rstrip())
        # A type whose codec is hand-written gets no derive for it: a lab's files write a choice
        # either as a bare string or as an object, which no derive can express.
        derive = "Debug, Clone, PartialEq" if t.get("codec") == "hand" else "Debug, Clone, PartialEq, Serialize, Deserialize"
        if not any(defaulted(f) for f in t["fields"]):
            derive += ", Default"
        out += [f"#[derive({derive})]"]
        if t.get("codec") != "hand":
            out.append('#[serde(rename_all = "camelCase")]')
        out.append(f"pub struct {t['name']} {{")
        for f in t["fields"]:
            if f.get("about"):
                out.append(f"    /// {f['about']}")
            if t.get("codec") == "hand":
                out.append(f"    pub {rust_name(f)}: {rust_type(schema, f)},")
                continue
            if f["name"] in RENAMED:
                out.append(f'    #[serde(rename = "{f["name"]}")]')
            out += ["    " + line for line in rust_attrs(schema, f)]
            out.append(f"    pub {rust_name(f)}: {rust_type(schema, f)},")
        if t.get("extra"):
            out += [
                "    /// A setting this version has never heard of, kept so that it is handed back rather",
                "    /// than dropped. LabelForge has always done this; a reader that drops them turns a",
                "    /// newer program's file into a lossy round trip without saying so.",
                '    #[serde(flatten, skip_serializing_if = "BTreeMap::is_empty")]',
                "    pub extra: BTreeMap<String, serde_json::Value>,",
            ]
        out += ["}", ""]

    out += rust_written_default(schema)
    out += default_fns(schema)
    out += [
        "fn is_no(b: &bool) -> bool {",
        "    !*b",
        "}",
        "fn is_zero_u32(n: &u32) -> bool {",
        "    *n == 0",
        "}",
        "fn is_zero_i64(n: &i64) -> bool {",
        "    *n == 0",
        "}",
        "",
    ]
    # Only keep the helpers something uses, or clippy objects.
    used = "\n".join(out)
    for helper, ty in (("is_no", "bool"), ("is_zero_u32", "u32"), ("is_zero_i64", "i64")):
        if f'skip_serializing_if = "{helper}"' not in used:
            body = f"fn {helper}("
            start = used.index(body)
            end = used.index("}\n", start) + 2
            used = used[:start] + used[end:]
    return used


def rust_written_default(schema: dict) -> list[str]:
    out: list[str] = []
    for t in schema["types"]:
        odd = [f for f in t["fields"] if defaulted(f)]
        if not odd:
            continue
        named = ", ".join(f"`{f['name']}`" for f in odd)
        out += [
            f"/// Written out rather than derived, because {named} do not start empty.",
            "///",
            "/// A derived `Default` would give `allowCustom` false, while a field read from a file that does",
            "/// not mention it gets true -- so the same field would mean two things depending on whether it",
            "/// was built or loaded. A test says so.",
            f"impl Default for {t['name']} {{",
            "    fn default() -> Self {",
            "        Self {",
        ]
        for f in t["fields"]:
            if defaulted(f):
                value = f"{t['name'].lower()}_{f['name'].lower()}_default()"
            elif inner := listed(f["type"]):
                value = "vec![]"
            elif enum_of(schema, f["type"]):
                value = f"{f['type']}::default()"
            else:
                value = RUST_EMPTY[f["type"]]
            out.append(f"            {rust_name(f)}: {value},")
        if t.get("extra"):
            out.append("            extra: BTreeMap::new(),")
        out += ["        }", "    }", "}", ""]
    return out


# ---------------------------------------------------------------- the Python

PY_EMPTY = {"text": '""', "text?": "None", "flag": "False", "count": "0", "count?": "None", "int": "0", "any?": "None"}


def python(schema: dict) -> str:
    out = [
        f'"""{WARNING}',
        "",
        "The hand-written half of this binding is in forms.py, which imports these tables.",
        "",
        "Documents here are plain dictionaries, as they are everywhere in this binding, so a type is",
        "its table of what each setting means when the document leaves it out. That table is the",
        "reason this file exists: see the note in schema/forms.json.",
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
            f"#: What `{e['json']}` may be. {json.dumps(e['default'])} is what it means unset.",
            f"{e['name'].upper()}_VALUES: tuple[str, ...] = ({values})",
            "",
        ]

    for t in schema["types"]:
        out.append(f"#: What a {t['name'].lower()} means where it says nothing.")
        out.append(f"UNSAID_{t['name'].upper()}: dict[str, Any] = {{")
        for f in t["fields"]:
            if f.get("required"):
                continue
            if defaulted(f):
                value = repr(f["default"])  # a Python literal: True, not JSON's true
            elif listed(f["type"]):
                value = "[]"
            elif e := enum_of(schema, f["type"]):
                value = json.dumps(e["default"])
            else:
                value = PY_EMPTY[f["type"]]
            out.append(f"    {json.dumps(f['name'])}: {value},")
        out += ["}", ""]

    out += ["#: Every type's table, by the name the schema gives the type.", "UNSAID_BY_TYPE: dict[str, dict[str, Any]] = {"]
    for t in schema["types"]:
        out.append(f"    {json.dumps(t['name'])}: UNSAID_{t['name'].upper()},")
    out += ["}", ""]
    return "\n".join(out)


# ------------------------------------------------------------------- the C#

# A count is int here and u32 in Rust. C# callers pass ints around, and uint for a required count
# beside int? for an optional one made every call site cast one way or the other for no gain. The
# asymmetry that remains is that Rust refuses a negative count where C# would take it; a negative
# maxLength or minItems is nonsense either way, and the stricter reading belongs in the reference
# binding rather than in every consumer's arithmetic.
CS_TYPES = {"text": "string", "text?": "string?", "flag": "bool", "count": "int", "count?": "int?", "int": "long", "any?": "JsonNode?"}

CS_ENUM_CLASS = {"ConditionKind": "ConditionKinds", "ConditionInput": "ConditionInputs", "FieldKind": "FieldKinds"}


def camel(name: str) -> str:
    return "".join(part[:1].upper() + part[1:] for part in name.split("_"))


def xml(text: str) -> str:
    """Text fit for a C# doc comment.

    These are XML, so a schema note like `<key>_unit` reads as an unclosed element and the compiler
    says so. Backticks come out because XML has no use for them; the three XML characters go in as
    entities. Ampersand first, or it would escape the escapes.
    """
    out = text.replace("`", "")
    for char, entity in (("&", "&amp;"), ("<", "&lt;"), (">", "&gt;")):
        out = out.replace(char, entity)
    return out


def cs_init(schema: dict, f: dict) -> str:
    if defaulted(f):
        value = f["default"]
        if isinstance(value, bool):
            return " = true;" if value else ""
        if isinstance(value, str):
            return f" = {json.dumps(value)};"
        return f" = {value};"
    if f["type"] == "text":
        return ' = "";'
    if listed(f["type"]):
        return " = [];"
    if e := enum_of(schema, f["type"]):
        name = CS_ENUM_CLASS.get(e["name"], e["name"] + "s")
        default = next(v["name"] for v in e["values"] if v["json"] == e["default"])
        return f" = {name}.{default};"
    return ""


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
        "using System.Text.Json.Nodes;",
        "using System.Text.Json.Serialization;",
        "",
        "namespace LabDomain;",
        "",
    ]

    for e in schema["enums"]:
        name = CS_ENUM_CLASS.get(e["name"], e["name"] + "s")
        out += ["/// <summary>" + xml(" ".join(about_of(e)[:1])) + "</summary>", f"public static class {name}", "{"]
        for v in e["values"]:
            if v.get("about"):
                out.append(f"    /// <summary>{xml(v['about'])}</summary>")
            out.append(f'    public const string {v["name"]} = {json.dumps(v["json"])};')
        out += ["}", ""]

    for t in schema["types"]:
        out += ["/// <summary>" + xml(" ".join(about_of(t)[:1])) + "</summary>"]
        if t.get("codec") == "hand":
            out.append(f"[JsonConverter(typeof({t['name']}Converter))]")
        out += [f"public sealed partial class {t['name']}", "{"]
        if t.get("extra"):
            out += [
                "    /// <summary>A setting this version has never heard of, kept so that it is handed back rather than dropped.</summary>",
                "    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }",
                "",
            ]
        for f in t["fields"]:
            if f.get("about"):
                out.append(f"    /// <summary>{xml(f['about'])}</summary>")
            name = f.get("cs") or camel(f["name"])
            out.append(f"    [JsonPropertyName({json.dumps(f['name'])})] public {cs_type(schema, f)} {name} {{ get; set; }}{cs_init(schema, f)}")
        out += ["}", ""]
    return "\n".join(out)


def cs_type(schema: dict, f: dict) -> str:
    if inner := listed(f["type"]):
        return f"List<{inner}>"
    if enum_of(schema, f["type"]):
        return "string"  # an enum is a string here, with its values in a static class
    return CS_TYPES[f["type"]]


# ------------------------------------------------------------------- running


def main() -> int:
    schema = load()
    for t in schema["types"]:  # so a default's helper can be named after its type
        for f in t["fields"]:
            f["_type"] = t["name"]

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
