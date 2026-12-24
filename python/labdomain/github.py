"""Modules, templates and data in repositories on GitHub: labdomain's Rust library, called from Python.

    repo = Repository("me/lab-data", token=token)
    for known in repo.look_up("SL-A0004"):
        print(known["study"], known["item"]["stains"])

Calls wait for GitHub. The token is the program's to keep (the `keyring` package is one way); it is only sent to GitHub.
"""

from __future__ import annotations

import ctypes
import json
import os
import sys
from pathlib import Path
from typing import Any

__all__ = ["GitHubError", "Repository", "hash_text", "repo_name", "token_page"]


class GitHubError(Exception):
    """What went wrong, in words for a person. `kind`: said, offline, missing, moved or changed."""

    def __init__(self, kind: str, message: str) -> None:
        super().__init__(message)
        self.kind = kind


_library: ctypes.CDLL | None = None


def _load() -> ctypes.CDLL:
    global _library
    if _library is None:
        name = {"win32": "labdomain.dll", "darwin": "liblabdomain.dylib"}.get(sys.platform, "liblabdomain.so")
        path = os.environ.get("LABDOMAIN_LIBRARY") or str(Path(__file__).parent / "native" / name)
        lib = ctypes.CDLL(path)
        lib.labdomain_call.argtypes, lib.labdomain_call.restype = [ctypes.c_char_p], ctypes.c_void_p
        lib.labdomain_free.argtypes, lib.labdomain_free.restype = [ctypes.c_void_p], None
        _library = lib
    return _library


def _call(**request: Any) -> Any:
    lib = _load()
    reply = lib.labdomain_call(json.dumps(request).encode())
    try:
        answer = json.loads(ctypes.string_at(reply))
    finally:
        lib.labdomain_free(reply)
    if "error" in answer:
        raise GitHubError(answer["error"], answer["message"])
    return answer["ok"]


def repo_name(typed: str) -> str | None:
    """"owner/name" from what a person types or pastes; None: it isn't a repository."""
    return _call(do="repo_name", repo=typed)


def token_page(app: str, repo: str) -> str:
    """GitHub's page to make a token for one repository, filled in."""
    return _call(do="token_page", app=app, repo=repo)


def hash_text(text: str) -> str:
    """Git's hash of a text, to compare with `Repository.files`."""
    return _call(do="hash", text=text)


class Repository:
    """A repository that holds modules, templates or data. A public one can be read without a token."""

    def __init__(self, name: str, token: str | None = None, cache: str | os.PathLike[str] | None = None, api: str | None = None) -> None:
        self.name = name
        self._with = {"repo": name, "token": token, "cache": None if cache is None else str(cache), "api": api}

    def __repr__(self) -> str:
        return f"Repository({self.name!r})"  # (never the token)

    def info(self) -> dict[str, Any]:
        """name, private, branch, role (None: not marked yet)"""
        return _call(do="info", **self._with)

    def mark(self, role: str) -> dict[str, Any]:
        """Say what it holds: modules, templates, data or labels."""
        return _call(do="mark", role=role, **self._with)

    def check_save(self) -> None:
        """Raises, saying why, if the token can't save there."""
        _call(do="can_save", **self._with)

    def files(self) -> dict[str, str]:
        """Its files: path, and the hash of the contents."""
        return _call(do="files", **self._with)

    def file(self, path: str) -> str | None:
        return _call(do="file", path=path, **self._with)

    def read(self, hash: str) -> str:
        return _call(do="read", hash=hash, **self._with)

    def look_up(self, code: str) -> list[dict[str, Any]]:
        """What a code on a label stands for, as last pushed by labtrack: graph, node, study, item."""
        return _call(do="look_up", code=code, **self._with)

    def save(self, files: dict[str, str | None], message: str, seen: dict[str, str | None] | None = None) -> dict[str, str | None]:
        """Save files in one commit (None: remove it). `seen`: the hash each had when it was read; if one has changed
        since, nothing is saved (`GitHubError.kind` "changed"). Returns the new hashes."""
        return _call(do="save", files=files, message=message, seen=seen or {}, **self._with)
