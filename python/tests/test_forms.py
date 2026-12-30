"""The bindings must agree about a condition, not merely parse it."""

import json
import pathlib

from labdomain import forms

VECTORS = pathlib.Path(__file__).resolve().parents[2] / "test-vectors"


def test_the_shared_sheet_reads_the_same_way():
    sheet = json.loads((VECTORS / "forms.json").read_text())
    want = (VECTORS / "forms.lines").read_text()
    assert forms.as_lines(sheet) == want


def test_a_field_that_says_nothing_means_what_the_contract_says():
    # The bug this is here for: a dropdown that does not mention `allowCustom` takes a typed value,
    # and a binding that assumed otherwise would render the same condition differently with nothing
    # in the file to show why.
    bare = {"key": "buffer", "type": "dropdown"}
    assert forms.setting(bare, "allowCustom") is True
    assert forms.setting(bare, "required") is False
    assert forms.naming(bare) == "Buffer"


def test_the_same_setting_can_mean_different_things_in_different_places():
    # A condition is answered unless it says otherwise; one of its fields is not. Reading a field's
    # default for a condition, or the other way round, silently inverts it.
    assert forms.setting({"id": "medium"}, "required", "Condition") is True
    assert forms.setting({"key": "supplements"}, "required") is False


def test_what_a_field_is_called_falls_back_to_its_key():
    assert forms.naming({"key": "plate_reader"}) == "Plate reader"
    assert forms.naming({"key": "plate_reader", "label": "Reader"}) == "Reader"


def test_a_prefix_in_full_falls_back_to_the_short_one():
    short = {"key": "days", "prefix": "d"}
    assert (forms.before(short), forms.before(short, True)) == ("d", "d")
    both = {"key": "conc", "prefix": "c", "detailPrefix": "at "}
    assert (forms.before(both), forms.before(both, True)) == ("c", "at ")


def test_an_option_is_read_however_the_file_wrote_it():
    # A lab's files write most options as bare strings; only the ones needing a short form for a
    # narrow label are objects. A binding that handled one and not the other would read half a file.
    assert forms.choice("SOX2") == {"value": "SOX2", "short": None}
    assert forms.choice({"value": "Vehicle", "short": "Veh"}) == {"value": "Vehicle", "short": "Veh"}
    assert forms.briefly("SOX2") == "SOX2"
    assert forms.briefly({"value": "Vehicle", "short": "Veh"}) == "Veh"


def test_a_condition_with_no_fields_still_says_what_it_asks():
    # organoid_age is one, and so is every other single-value condition. An earlier draft of this
    # vocabulary could not express any of it.
    age = json.loads((VECTORS / "forms.json").read_text())["conditions"][-1]
    assert forms.asks_one(age)
    assert forms.setting(age, "input", "Condition") == "number"
    assert forms.before(age, True) == "day "
    assert forms.setting(age, "required", "Condition") is True
