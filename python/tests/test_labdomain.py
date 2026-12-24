"""The files in test-vectors/ are read alike by every version of labdomain."""

import json
from pathlib import Path

import labdomain
import pytest

VECTORS = Path(__file__).parents[2] / "test-vectors"


@pytest.mark.parametrize("path", sorted(VECTORS.glob("*.json")), ids=lambda p: p.stem)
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
