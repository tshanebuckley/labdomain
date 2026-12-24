# labdomain

What the lab's programs mean by a **slide**, a **tube**, a **stain**, an **exposure** or a **storage place** when they hand things to one
another, and how that fits in a QR code. The vocabulary and the code are in [SPEC.md](SPEC.md).

| Program | |
| --- | --- |
| labtrack | shows a job as one or more QR codes: *print a label for each of these* |
| [LabelForge](https://github.com/tshanebuckley/LabelForge) | scans it, chooses a template and prints |

Conditions and stains use LabelForge's condition files and their ids. Nothing is encrypted: a code can be read by anyone who sees
the screen. For a private link there is [lablink](https://github.com/tshanebuckley/lablink).

## What is here

| Folder | |
| --- | --- |
| `rust/` | the crate `labdomain`: `Doc`, `Item`..., and with the feature `github`: `github`, `data`, `files` |
| `rust/ffi/` | the same GitHub functions for other languages: one C function, JSON in and out |
| `dotnet/LabDomain/` | the package `LabDomain` for .NET 8 and later: the vocabulary in C#, no native library |
| `dotnet/LabDomain.GitHub/` | the package `LabDomain.GitHub`: `Repository`, on the Rust library |
| `python/` | `labdomain` for Python 3.10 and later: `read`, `code`, `join`; and `labdomain.github`, on the Rust library |
| `test-vectors/` | documents and their codes, which all three read alike |

The QR format is small, so each language has its own code for it. GitHub is not: that is written once, in Rust.

## GitHub

Modules, templates and data are shared through repositories, any number of them, public or private. Each has **one** role, in a file at
its root: `.labdomain` with `{ "labdomain": 1, "holds": "data" }`. (LabelForge's `.labelforge` is read too.) What a data repository looks like,
and the rules, are in [SPEC.md](SPEC.md#repositories).

- **What is missing is exchanged; nothing is synced.** Both sides are compared by the ids of their entries.
- **Nobody is overwritten.** A commit is made on top of what was read, and refused when someone else saved in between.
- **Tokens** are kept by the program, and only sent to GitHub: one fine-grained token per repository (*Contents: read and write*).

```csharp
var data = new Repository("me/lab-data", token);
foreach (var known in await data.LookUpAsync("SL-A0004")) ...
```

## Using it

Neither package is published yet. Rust: `labdomain = { git = "https://github.com/tshanebuckley/labdomain", tag = "v0.2.0", features = ["github"] }` once this repository
is on GitHub. .NET: put `LabDomain.<version>.nupkg` in a folder and name it as a package source.

## Building

    cd rust && cargo test --workspace --features stand-in
    cargo build --workspace --examples --features stand-in && cargo build --workspace   # (for the tests of the others)
    dotnet run --project dotnet/LabDomain.Tests
    cd python && PYTHONPATH=. pytest
    dotnet pack dotnet/LabDomain -c Release -o dist

## Changing the vocabulary

A new optional field needs no new version: older programs ignore it. Add it to SPEC.md, to the three implementations and to a test vector. A
change that an older program would get wrong raises `lab` (and `VERSION` in each), and older programs then refuse the code and say so.

MIT. See [LICENSE](LICENSE).
