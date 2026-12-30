"""Written by tools/generate.py from schema/forms.json. Do not edit; edit the schema.

The hand-written half of this binding is in forms.py, which imports these tables.

Documents here are plain dictionaries, as they are everywhere in this binding, so a type is
its table of what each setting means when the document leaves it out. That table is the
reason this file exists: see the note in schema/forms.json.
"""

from __future__ import annotations

from typing import Any

#: What a each may be. The first is what it means unset.
EACH_VALUES: tuple[str, ...] = ("batch", "every")

#: What a kind may be. The first is what it means unset.
KIND_VALUES: tuple[str, ...] = ("text", "dropdown", "number", "date", "items")

#: What a condition means where it says nothing.
UNSAID_CONDITION: dict[str, Any] = {
    "about": "",
    "each": "batch",
    "fields": [],
    "since": None,
}

#: What a field means where it says nothing.
UNSAID_FIELD: dict[str, Any] = {
    "label": None,
    "kind": "text",
    "about": "",
    "options": [],
    "open": True,
    "needed": False,
    "longest": None,
    "before": None,
    "before_detail": None,
    "label_detail": None,
    "units": [],
    "unit_apart": "",
    "once": False,
    "of": None,
    "fewest": None,
    "most": None,
    "start": None,
}

#: What a choice means where it says nothing.
UNSAID_CHOICE: dict[str, Any] = {
    "short": None,
}

#: What a sheet means where it says nothing.
UNSAID_SHEET: dict[str, Any] = {
    "from": "",
    "name": "",
}

#: Every type's table, by the name the schema gives the type.
UNSAID_BY_TYPE: dict[str, dict[str, Any]] = {
    "Condition": UNSAID_CONDITION,
    "Field": UNSAID_FIELD,
    "Choice": UNSAID_CHOICE,
    "Sheet": UNSAID_SHEET,
}
