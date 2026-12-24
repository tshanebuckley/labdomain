"""The Rust library through Python, against the stand-in for GitHub. Skipped where they aren't built."""

import os
import subprocess
from pathlib import Path

import pytest

RUST = Path(__file__).parents[2] / "rust" / "target" / "debug"
HUB = RUST / "examples" / ("stand_in.exe" if os.name == "nt" else "stand_in")
LIBRARY = next((p for n in ("liblabdomain.so", "liblabdomain.dylib", "labdomain.dll") if (p := RUST / n).exists()), None)

pytestmark = pytest.mark.skipif(not HUB.exists() or LIBRARY is None, reason="cargo build --workspace --examples --features stand-in")


@pytest.fixture
def api(monkeypatch):
    monkeypatch.setenv("LABDOMAIN_LIBRARY", str(LIBRARY))
    hub = subprocess.Popen([HUB], stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True)
    yield hub.stdout.readline().strip()
    hub.communicate("\n", timeout=10)


def test_a_repository(api, tmp_path):
    from labdomain.github import GitHubError, Repository, hash_text, repo_name, token_page

    data = Repository("lab/data", "tok", cache=tmp_path, api=api)
    assert data.info() == {"name": "lab/data", "private": True, "branch": "main", "role": "data"}
    [known] = data.look_up("sl-a0004")
    assert known["study"] == "HSV-1 in organoids" and known["item"]["type"] == "Slide"
    assert "tok" not in repr(data)

    mine = Repository("lab/open", "tok", api=api)
    mine.mark("templates")
    first = mine.save({"templates/µ.json": "1"}, "one", seen={"templates/µ.json": None})
    assert first["templates/µ.json"] == hash_text("1")
    with pytest.raises(GitHubError) as e:
        mine.save({"templates/µ.json": "2"}, "two", seen={"templates/µ.json": None})
    assert e.value.kind == "changed"
    assert Repository("lab/open", api=api).file("templates/a.json") is None
    with pytest.raises(GitHubError, match="can only be read"):
        Repository("lab/open", api=api).check_save()
    with pytest.raises(GitHubError, match="expired or revoked"):
        Repository("lab/data", "old", api=api).info()
    assert repo_name("https://github.com/me/x") == "me/x" and token_page("app", "me/x").startswith("https://github.com/")
