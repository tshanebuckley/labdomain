"""labdomain: what a lab's programs mean by a slide, a tube, a stain or a storage place when they hand things to one
another, and how that fits in a QR code. See SPEC.md. Documents are plain dictionaries.

    doc = labdomain.read(scanned_text)          # one QR code
    text = labdomain.code(doc)
    whole = labdomain.join([doc1, doc2])        # the parts of a job, in any order; None until all are there
"""

from __future__ import annotations

import json
import zlib
from typing import Any

__version__ = "0.5.0"
VERSION = 1  # of the vocabulary
PREFIX = "LABDOMAIN1:"
MAX_DOC = 256 * 1024

#: What a program calls a message carrying one of these documents, when it sends it over a link that
#: names what it carries (lablink's ``kind``, say). It is here, in the vocabulary all of them already
#: share, because it is the name of *this* thing: a labdomain document. A sender and a receiver that
#: both use labdomain therefore agree on it without agreeing anything with each other, and nothing in
#: labdomain knows or needs the link it travels over.
LINK_KIND = "labdomain.document"

#: The one field that carries the document, as :func:`code`. A link's field values may be scalars
#: only, and a document is not one, so what travels is its compact code.
LINK_FIELD = "document"
_ALPHABET = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:"


class LabDomainError(ValueError):
    """A text that is not a labdomain code this version reads, in words for a person."""


def is_code(text: str) -> bool:
    """Whether a scanned text is a labdomain code (it may still be damaged)."""
    return text.lstrip().startswith(PREFIX)


def code(doc: dict[str, Any]) -> str:
    """A document as the text of one QR code."""
    data = json.dumps(doc, ensure_ascii=False, separators=(",", ":")).encode()
    return f"{PREFIX}{_base45(zlib.compress(data, 9))}:"


def read(text: str) -> dict[str, Any]:
    """The document in a scanned text."""
    text = text.strip()
    if not text.startswith(PREFIX):
        raise LabDomainError("not a labdomain code")
    if not text.endswith(":") or len(text) == len(PREFIX):
        raise LabDomainError("the code is cut off: scan it again")
    try:
        unpack = zlib.decompressobj()
        data = unpack.decompress(_unbase45(text[len(PREFIX) : -1]), MAX_DOC)
        if not unpack.eof:
            raise ValueError("too large, or cut short")
        doc = json.loads(data)
    except (zlib.error, ValueError) as e:
        raise LabDomainError("the code is damaged: scan it again") from e
    version = doc.get("lab") if isinstance(doc, dict) else None
    if not isinstance(version, int):
        raise LabDomainError("the code holds something else")
    if version > VERSION:
        raise LabDomainError("the code was made by a newer program: update this one")
    return doc


def join(parts: list[dict[str, Any]]) -> dict[str, Any] | None:
    """The whole job, from its parts in any order (the same one twice is fine); None while some are missing."""
    if not parts or "part" not in parts[-1]:
        return parts[-1] if parts else None
    last = parts[-1]
    of = last["part"][1]
    found = {p["part"][0]: p for p in parts if p.get("job") == last.get("job") and p.get("part", [0, 0])[1] == of}
    if set(found) != set(range(1, of + 1)):
        return None
    whole = {k: v for k, v in last.items() if k != "part"}
    whole["items"] = [item for n in sorted(found) for item in found[n].get("items", [])]
    return whole


def _base45(data: bytes) -> str:
    out = []
    for i in range(0, len(data), 2):
        pair = data[i : i + 2]
        n = int.from_bytes(pair, "big")
        for _ in range(len(pair) + 1):
            n, digit = divmod(n, 45)
            out.append(_ALPHABET[digit])
    return "".join(out)


def _unbase45(text: str) -> bytes:
    out = bytearray()
    for i in range(0, len(text), 3):
        n = 0
        group = text[i : i + 3]
        for c in reversed(group):
            n = n * 45 + _ALPHABET.index(c)  # (ValueError: not one of its characters)
        if len(group) < 2 or n >= 256 ** (len(group) - 1):
            raise ValueError("not base 45")
        out += n.to_bytes(len(group) - 1, "big")
    return bytes(out)

def made_from(item: dict) -> list[dict]:
    """What an item was made from: a list of ``{"code", "well", "taken"}``.

    Each entry names a code, not an id. Until labdomain 1 this was a line of text under
    ``details["From"]``, with the codes joined by commas and a well joined to its code by a space,
    so ``P-0001 A5`` and a code containing a space read alike. Nothing reads that key now.
    """
    return list(item.get("made_from") or [])


def source_named(source: dict) -> str:
    """What to print for one of them: the code, and the well where there is one."""
    code = str(source.get("code") or "")
    well = source.get("well")
    return f"{code} {well}" if well else code
