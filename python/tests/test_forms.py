"""The bindings must agree about a form, not merely parse it."""

import json
import pathlib

from labdomain import forms

VECTORS = pathlib.Path(__file__).resolve().parents[2] / "test-vectors"


def test_the_shared_sheet_reads_the_same_way():
    sheet = json.loads((VECTORS / "forms.json").read_text())
    want = (VECTORS / "forms.lines").read_text()
    assert forms.as_lines(sheet) == want


def test_a_field_that_says_nothing_means_what_the_contract_says():
    # The bug this is here for: a dropdown that does not mention `open` takes a typed value, and a
    # binding that assumed otherwise would render the same form differently with nothing to show why.
    bare = {"key": "buffer", "kind": "dropdown"}
    assert forms.setting(bare, "open") is True
    assert forms.setting(bare, "needed") is False
    assert forms.naming(bare) == "Buffer"


def test_what_a_field_is_called_falls_back_to_its_key():
    assert forms.naming({"key": "plate_reader"}) == "Plate reader"
    assert forms.naming({"key": "plate_reader", "label": "Reader"}) == "Reader"


def test_a_prefix_in_full_falls_back_to_the_short_one():
    short = {"key": "days", "before": "d"}
    assert (forms.before(short), forms.before(short, True)) == ("d", "d")
    both = {"key": "conc", "before": "c", "before_detail": "at "}
    assert (forms.before(both), forms.before(both, True)) == ("c", "at ")
