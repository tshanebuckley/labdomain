"""The files in test-vectors/ are read alike by every version of labdomain."""

import json
from pathlib import Path

import labdomain
import pytest

VECTORS = Path(__file__).parents[2] / "test-vectors"


# A .json with no .txt beside it is some other fixture, not a document vector.
@pytest.mark.parametrize(
    "path", sorted(p for p in VECTORS.glob("*.json") if p.with_suffix(".txt").exists()), ids=lambda p: p.stem
)
def test_vectors(path):
    doc = labdomain.read(path.with_suffix(".txt").read_text(encoding="utf-8"))
    assert doc == json.loads(path.read_text(encoding="utf-8"))
    assert labdomain.read(labdomain.code(doc)) == doc


def test_says_what_is_wrong():
    good = (VECTORS / "slides.txt").read_text(encoding="utf-8")

    def why(text):
        with pytest.raises(labdomain.LabDomainError) as e:
            labdomain.read(text)
        return str(e.value)

    assert "not a labdomain" in why("LabelForge slide")
    assert "cut off" in why(good[:-1])
    for i in range(len(labdomain.PREFIX), len(good) - 1, 37):
        assert "damaged" in why(good[:i] + ("B" if good[i] == "A" else "A") + good[i + 1 :])
    assert "newer" in why(labdomain.code({"lab": 2}))
    assert labdomain.read(f"  {good}\r\n")


def test_parts_in_any_order():
    part = lambda n: {"lab": 1, "job": "a", "part": [n, 2], "items": [{"code": f"T{n}"}]}  # noqa: E731
    assert labdomain.join([part(2)]) is None
    assert labdomain.join([part(2), part(2)]) is None
    whole = labdomain.join([part(2), part(1)])
    assert [i["code"] for i in whole["items"]] == ["T1", "T2"] and "part" not in whole


def test_a_carried_document_is_named_alike_in_every_binding():
    """The name lives in labdomain so that programs sharing this vocabulary agree on it without
    agreeing anything with each other. test-vectors/link.json is what every binding is checked
    against."""
    import json
    import pathlib

    want = json.loads((pathlib.Path(__file__).parents[2] / "test-vectors" / "link.json").read_text())
    assert want["kind"] == labdomain.LINK_KIND
    assert want["field"] == labdomain.LINK_FIELD
    assert labdomain.LINK_KIND.startswith("labdomain.")  # (it names the document, not the link)


def test_what_a_thing_was_made_from_is_a_list_of_codes():
    """Lineage is a list of codes, not a line of text.

    It was ``details["From"]`` until labdomain 1: the codes joined with commas, a well joined to its
    code with a space, so ``P-0001 A5`` and a code containing a space read alike.
    """
    doc = labdomain.read((VECTORS / "tubes.txt").read_text(encoding="utf-8"))
    items = doc["items"]

    one = labdomain.made_from(items[0])
    assert len(one) == 1
    assert (one[0]["code"], one[0]["well"], one[0]["taken"]) == ("P-0001", "A5", 50000)
    assert labdomain.source_named(one[0]) == "P-0001 A5"

    # Several sources stay several, which the joined string could not promise.
    assert [labdomain.source_named(s) for s in labdomain.made_from(items[1])] == ["P-0001 A6", "P-0002 B1"]

    # And nothing is left behind in the bag it used to travel in.
    assert all("From" not in (i.get("details") or {}) for i in items)
