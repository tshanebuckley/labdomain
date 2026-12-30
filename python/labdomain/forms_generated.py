"""Written by tools/generate.py from schema/forms.json. Do not edit; edit the schema.

The hand-written half of this binding is in forms.py, which imports these tables.

Documents here are plain dictionaries, as they are everywhere in this binding, so a type is
its table of what each setting means when the document leaves it out. That table is the
reason this file exists: see the note in schema/forms.json.
"""

from __future__ import annotations

from typing import Any

#: What `kind` may be. "set" is what it means unset.
CONDITIONKIND_VALUES: tuple[str, ...] = ("set", "single")

#: What `input` may be. "dropdown" is what it means unset.
CONDITIONINPUT_VALUES: tuple[str, ...] = ("text", "dropdown", "number")

#: What `type` may be. "text" is what it means unset.
FIELDKIND_VALUES: tuple[str, ...] = ("text", "dropdown", "number", "date", "items")

#: What a condition means where it says nothing.
UNSAID_CONDITION: dict[str, Any] = {
    "schemaVersion": 1,
    "description": "",
    "kind": "set",
    "input": "dropdown",
    "options": [],
    "allowCustom": True,
    "default": None,
    "maxLength": None,
    "prefix": None,
    "detailPrefix": None,
    "required": True,
    "fields": [],
    "format": None,
    "detailFormat": None,
    "joiner": ', ',
    "maxItems": None,
    "order": 0,
    "replaces": False,
}

#: What a field means where it says nothing.
UNSAID_FIELD: dict[str, Any] = {
    "label": None,
    "type": "text",
    "placeholder": None,
    "options": [],
    "allowCustom": True,
    "required": False,
    "maxLength": None,
    "prefix": None,
    "detailPrefix": None,
    "detailLabel": None,
    "units": [],
    "unitSeparator": "",
    "format": None,
    "unique": False,
    "condition": None,
    "minItems": 0,
    "maxItems": None,
    "default": None,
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
