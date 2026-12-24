//! labdomain's GitHub functions for .NET, Python and anything else that can call C.
//!
//! There is one function: `labdomain_call` takes a JSON object (UTF-8, ended by a zero) and gives one back,
//! which `labdomain_free` takes again. Calls wait for GitHub, so make them off the screen's thread; they can be made
//! from several threads at once.
//!
//! In: `{ "do": "file", "repo": "owner/name", "token": "...", ... }`. Out: `{ "ok": ... }`, or
//! `{ "error": "missing", "message": "in words, for the person" }`. The error is one of `said`, `offline`, `missing`,
//! `moved`, `changed`. See SPEC.md for what each `do` takes and gives.

use labdomain::github::{hash, repo_name, token_page, Error, Repo, Role};
use labdomain::{data, github};
use serde_json::{json, Value};
use std::collections::BTreeMap;
use std::ffi::{c_char, CStr, CString};
use std::panic::catch_unwind;
use std::path::Path;

/// # Safety
/// `request` is null or a text ended by a zero.
#[no_mangle]
pub unsafe extern "C" fn labdomain_call(request: *const c_char) -> *mut c_char {
    let text = if request.is_null() { "" } else { CStr::from_ptr(request).to_str().unwrap_or("") };
    // (Nothing may unwind into another language.)
    let reply =
        catch_unwind(|| call(text)).unwrap_or_else(|_| json!({ "error": "said", "message": "labdomain failed inside" }).to_string());
    CString::new(reply.replace('\0', "")).map_or(std::ptr::null_mut(), CString::into_raw)
}

/// # Safety
/// `reply` is null or came from `labdomain_call`, and wasn't given back before.
#[no_mangle]
pub unsafe extern "C" fn labdomain_free(reply: *mut c_char) {
    if !reply.is_null() {
        drop(CString::from_raw(reply));
    }
}

enum Wrong {
    GitHub(Error),
    /// A file is not as it was when it was last read.
    Changed(String),
}
impl From<Error> for Wrong {
    fn from(e: Error) -> Self {
        Wrong::GitHub(e)
    }
}
fn said(text: impl Into<String>) -> Wrong {
    Wrong::GitHub(Error::Said(text.into()))
}

/// A request and its reply, as text.
pub fn call(request: &str) -> String {
    let done = match serde_json::from_str::<Value>(request) {
        Ok(v) => answer(&v),
        Err(_) => Err(said("The request isn't JSON")),
    };
    let reply = match done {
        Ok(v) => json!({ "ok": v }),
        Err(Wrong::Changed(path)) => {
            json!({ "error": "changed", "path": path, "message": format!("Someone changed {path} since. Get it first") })
        }
        Err(Wrong::GitHub(e)) => {
            let kind = match e {
                Error::Said(_) => "said",
                Error::Offline(_) => "offline",
                Error::Missing => "missing",
                Error::Moved => "moved",
            };
            json!({ "error": kind, "message": e.to_string() })
        }
    };
    reply.to_string()
}

fn answer(v: &Value) -> Result<Value, Wrong> {
    let word = |k: &str| v[k].as_str().unwrap_or_default();
    let role = || serde_json::from_value::<Role>(v["role"].clone()).map_err(|_| said("role: modules, templates, data or labels"));
    match word("do") {
        "repo_name" => return Ok(json!(repo_name(word("repo")))),
        "token_page" => return Ok(json!(token_page(word("app"), word("repo")))),
        "hash" => return Ok(json!(hash(word("text")))),
        _ => {}
    }
    let mut repo = Repo::new(word("repo"), v["token"].as_str())?;
    if let Some(api) = v["api"].as_str() {
        repo = repo.at(api);
    }
    if let Some(cache) = v["cache"].as_str() {
        repo = repo.cached(Path::new(cache));
    }
    let info = |i: github::Info| json!(i);
    match word("do") {
        "info" => Ok(info(repo.info()?)),
        "mark" => {
            repo.mark(role()?)?;
            Ok(info(repo.info()?))
        }
        "can_save" => Ok(json!(repo.can_save().map(|_| true)?)),
        // Paths and hashes of its files.
        "files" => Ok(json!(repo.snapshot()?.files)),
        "file" => Ok(json!(repo.file(word("path"))?)),
        "read" => Ok(json!(repo.read(word("hash"))?)),
        "look_up" => Ok(json!(data::look_up(&repo, word("code"))?)),
        "save" => save(&repo, v),
        other => Err(said(format!("labdomain doesn't know {other:?}"))),
    }
}

/// `files`: path to text (null: remove it). `seen`: path to the hash it had when it was read (null: it wasn't there);
/// if it has another one now, nothing is saved. Files that aren't in `seen` are saved whatever is there.
fn save(repo: &Repo, v: &Value) -> Result<Value, Wrong> {
    let mut files: BTreeMap<String, Option<String>> = BTreeMap::new();
    for (path, text) in v["files"].as_object().ok_or_else(|| said("files: path to text"))? {
        files.insert(path.clone(), text.as_str().map(String::from));
    }
    let message = v["message"].as_str().filter(|m| !m.trim().is_empty()).ok_or_else(|| said("message: what the change is"))?;
    for _ in 0..6 {
        let there = repo.snapshot()?;
        for (path, seen) in v["seen"].as_object().into_iter().flatten() {
            if there.files.get(path).map(String::as_str) != seen.as_str() {
                return Err(Wrong::Changed(path.clone()));
            }
        }
        match repo.commit(&there, &files, message) {
            Ok(after) => return Ok(json!(files.keys().map(|p| (p.clone(), after.files.get(p).cloned())).collect::<BTreeMap<_, _>>())),
            // Someone saved something else at that moment: look again, and save on top of it.
            Err(Error::Moved) => continue,
            Err(e) => return Err(e.into()),
        }
    }
    Err(Error::Moved.into())
}

#[cfg(test)]
mod tests {
    use super::*;
    use labdomain::stand_in::StandIn;

    #[test]
    fn everything_by_its_name() {
        let hub = StandIn::new();
        hub.create("lab/t", false, "tok");
        let ask = |mut v: Value| -> Value {
            v["repo"] = json!("lab/t");
            v["api"] = json!(hub.address);
            serde_json::from_str(&call(&v.to_string())).unwrap()
        };
        assert_eq!(ask(json!({ "do": "mark", "role": "templates", "token": "tok" }))["ok"]["role"], "templates");
        let save = |text: &str, seen: Value| {
            ask(json!({ "do": "save", "token": "tok", "message": "m", "files": { "a.json": text }, "seen": { "a.json": seen } }))
        };
        let first = save("1", Value::Null);
        assert_eq!(first["ok"]["a.json"], hash("1"));
        assert_eq!(save("2", Value::Null)["error"], "changed");
        assert_eq!(save("2", first["ok"]["a.json"].clone())["ok"]["a.json"], hash("2"));
        assert_eq!(ask(json!({ "do": "file", "path": "a.json" }))["ok"], "2");
        assert_eq!(ask(json!({ "do": "file", "path": "b.json" }))["ok"], Value::Null);
        assert_eq!(ask(json!({ "do": "look_up", "code": "SL-1" }))["ok"], json!([]));
        assert_eq!(ask(json!({ "do": "save", "message": "m", "files": {} }))["error"], "said");
        assert_eq!(ask(json!({ "do": "dance" }))["error"], "said");
        assert!(call("{").contains("isn't JSON"));
        assert!(call(r#"{"do":"token_page","app":"x","repo":"me/y"}"#).contains("target_name=me"));
    }
}
