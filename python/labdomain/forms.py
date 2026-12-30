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
    CONDITIONINPUT_VALUES,
    CONDITIONKIND_VALUES,
    FIELDKIND_VALUES,
    UNSAID_BY_TYPE,
    UNSAID_CHOICE,
    UNSAID_CONDITION,
    UNSAID_SHEET,
)
from .forms_generated import UNSAID_FIELD as UNSAID

__all__ = [
    "CONDITIONINPUT_VALUES",
    "CONDITIONKIND_VALUES",
    "FIELDKIND_VALUES",
    "UNSAID",
    "UNSAID_BY_TYPE",
    "UNSAID_CHOICE",
    "UNSAID_CONDITION",
    "UNSAID_SHEET",
    "as_lines",
    "asks_one",
    "before",
    "briefly",
    "choice",
    "fields_of",
    "naming",
    "setting",
]


def setting(thing: dict[str, Any], name: str, of: str = "Field") -> Any:
    """One setting, as the contract means it when the file is silent.

    ``of`` names the type, because the same setting can mean different things in different places:
    a condition is ``required`` unless it says otherwise, a field is not.
    """
    got = thing.get(name)
    return UNSAID_BY_TYPE[of].get(name) if got is None else got


def choice(option: Any) -> dict[str, Any]:
    """One option, however the file wrote it.

    A lab's files write an option either as ``"SOX2"`` or as ``{"value": "Vehicle", "short": "Veh"}``.
    This turns both into the second shape, so callers need only one.
    """
    if isinstance(option, str):
        return {"value": option, "short": None}
    return {"value": str(option.get("value", "")), "short": option.get("short")}


def briefly(option: Any) -> str:
    """What to print for an option where there is no room for the whole of it."""
    one = choice(option)
    return str(one["short"] or one["value"])


def naming(field: dict[str, Any]) -> str:
    """What to call a field on screen: what people call it, else its key tidied into words."""
    label = field.get("label")
    if label:
        return str(label)
    words = str(field.get("key", "")).replace("_", " ").replace("-", " ")
    return words[:1].upper() + words[1:]


def before(thing: dict[str, Any], detail: bool = False) -> str:
    """What goes before a value: in full where there is room, else the short form.

    Works for a field and for a condition that asks one question of its own, which keeps the same
    two settings at its own level.
    """
    short = thing.get("prefix") or ""
    if not detail:
        return str(short)
    full = thing.get("detailPrefix")
    return str(full if full is not None else short)


def fields_of(condition: dict[str, Any]) -> list[dict[str, Any]]:
    """What a condition asks. Empty: it asks one question of its own, described on the condition."""
    return list(condition.get("fields") or [])


def asks_one(condition: dict[str, Any]) -> bool:
    """Whether a condition asks one question of its own rather than a list of them."""
    return not fields_of(condition)


def as_lines(sheet: dict[str, Any]) -> str:
    """What every binding must say about a sheet of conditions, a line per question.

    Compared against ``test-vectors/forms.lines``. Agreeing on the parse is not enough: two bindings
    can read the same file and still disagree about what a field is called or whether a dropdown
    takes a typed value.
    """
    out = []
    for c in sheet.get("conditions") or []:
        out.append(f"{c.get('id', '')} {c.get('name', '')} {setting(c, 'kind', 'Condition')}")
        if asks_one(c):
            # Its one question lives on the condition itself. Without a line for it, a third of a
            # lab's conditions would pass through this check unexamined.
            out.append(
                "  {}.(value)\t{}\t{}\t{}\t{}\t{}\t{}".format(
                    c.get("id", ""),
                    setting(c, "input", "Condition"),
                    c.get("name", ""),
                    before(c, False) or "-",
                    before(c, True) or "-",
                    "true" if setting(c, "allowCustom", "Condition") else "false",
                    "true" if setting(c, "required", "Condition") else "false",
                )
            )
        for f in fields_of(c):
            out.append(
                "  {}.{}\t{}\t{}\t{}\t{}\t{}\t{}".format(
                    c.get("id", ""),
                    f.get("key", ""),
                    setting(f, "type"),
                    naming(f),
                    before(f, False) or "-",
                    before(f, True) or "-",
                    "true" if setting(f, "allowCustom") else "false",
                    "true" if setting(f, "required") else "false",
                )
            )
    return "\n".join(out) + "\n" if out else ""
