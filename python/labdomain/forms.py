"""What a program asks a person, so that a form written in one is rendered by another.

Conditions and fields are plain dictionaries, as documents are. The functions here are what a
binding has to agree about beyond parsing: what a field is called when it does not say, what goes
before a value on a label, and what a setting means when it is left out.

That last one is the whole reason this file exists rather than each program reading the JSON its own
way. A field that does not mention ``open`` means a dropdown *will* take a typed value; a binding
that defaults it the other way renders the same form differently, and nothing about the file would
tell you which was right. See SPEC.md, "Forms".

Those tables are no longer written here. They come from ``schema/forms.json`` by way of
``tools/generate.py`` and arrive in ``forms_generated.py``; this module re-exports them under the
names it has always used and adds what the generator does not write.
"""

from __future__ import annotations

from typing import Any

from .forms_generated import (  # noqa: F401  (re-exported: these are this module's public tables)
    EACH_VALUES,
    KIND_VALUES,
    UNSAID_BY_TYPE,
    UNSAID_CHOICE,
    UNSAID_CONDITION,
    UNSAID_SHEET,
)
from .forms_generated import UNSAID_FIELD as UNSAID

__all__ = [
    "EACH_VALUES",
    "KIND_VALUES",
    "UNSAID",
    "UNSAID_BY_TYPE",
    "UNSAID_CHOICE",
    "UNSAID_CONDITION",
    "UNSAID_SHEET",
    "as_lines",
    "before",
    "fields_of",
    "naming",
    "setting",
]


def setting(field: dict[str, Any], name: str) -> Any:
    """One of a field's settings, as the contract means it when the field is silent."""
    got = field.get(name)
    return UNSAID.get(name) if got is None else got


def naming(field: dict[str, Any]) -> str:
    """What to call a field on screen: what people call it, else its key tidied into words."""
    label = field.get("label")
    if label:
        return str(label)
    words = str(field.get("key", "")).replace("_", " ").replace("-", " ")
    return words[:1].upper() + words[1:]


def before(field: dict[str, Any], detail: bool = False) -> str:
    """What goes before a value: in full where there is room, else the short form."""
    short = field.get("before") or ""
    if not detail:
        return str(short)
    full = field.get("before_detail")
    return str(full if full is not None else short)


def fields_of(condition: dict[str, Any]) -> list[dict[str, Any]]:
    """What a condition asks."""
    return list(condition.get("fields") or [])


def as_lines(sheet: dict[str, Any]) -> str:
    """What every binding must say about a sheet of conditions, a line per field.

    Compared against ``test-vectors/forms.txt``. Agreeing on the parse is not enough: two bindings
    can read the same file and still disagree about what a field is called or whether a dropdown
    takes a typed value.
    """
    out = []
    for c in sheet.get("conditions") or []:
        each = c.get("each") or UNSAID_CONDITION["each"]
        out.append(f"{c.get('id', '')} {c.get('name', '')} {each}")
        for f in fields_of(c):
            out.append(
                "  {}.{}\t{}\t{}\t{}\t{}\t{}\t{}".format(
                    c.get("id", ""),
                    f.get("key", ""),
                    setting(f, "kind"),
                    naming(f),
                    before(f, False) or "-",
                    before(f, True) or "-",
                    "true" if setting(f, "open") else "false",
                    "true" if setting(f, "needed") else "false",
                )
            )
    return "\n".join(out) + "\n" if out else ""
