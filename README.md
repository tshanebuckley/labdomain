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
| `rust/` | the crate `labdomain`: `Doc`, `Item`..., `doc.codes()`, `Doc::read`, `Parts` |
| `dotnet/LabDomain/` | the package `LabDomain` for .NET 8 and later: the same in C#, no native library |
| `python/` | `labdomain` for Python 3.10 and later, no dependencies: `read`, `code`, `join` |
| `test-vectors/` | documents and their codes, which all three read alike |

The format is small, so each language has its own code for it instead of a wrapper around one library.

## Using it

Neither package is published yet. Rust: `labdomain = { git = "https://github.com/tshanebuckley/labdomain", tag = "v0.1.0" }` once this repository
is on GitHub. .NET: put `LabDomain.<version>.nupkg` in a folder and name it as a package source.

## Building

    cd rust && cargo test
    dotnet run --project dotnet/LabDomain.Tests
    cd python && PYTHONPATH=. pytest
    dotnet pack dotnet/LabDomain -c Release -o dist

## Changing the vocabulary

A new optional field needs no new version: older programs ignore it. Add it to SPEC.md, to the three implementations and to a test vector. A
change that an older program would get wrong raises `lab` (and `VERSION` in each), and older programs then refuse the code and say so.

MIT. See [LICENSE](LICENSE).
