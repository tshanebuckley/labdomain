//! Two computers and a repository, over HTTP, with a stand-in for GitHub.

use labdomain::data::{self, Entry, Push};
use labdomain::files;
use labdomain::github::{Error, Repo, Role};
use labdomain::stand_in::StandIn;
use labdomain::Item;
use serde_json::json;

fn entry(id: &str, origin: &str, what: &str) -> Entry {
    Entry::of(json!({ "id": id, "origin": origin, "action": what })).unwrap()
}
fn push(graph: &str, entries: &[Entry]) -> Push {
    Push { graphs: [(graph.to_string(), entries.to_vec())].into(), ..Default::default() }
}
fn repo(hub: &StandIn, name: &str, token: Option<&str>) -> Repo {
    Repo::new(name, token).unwrap().at(&hub.address)
}

#[test]
fn only_what_is_missing_goes_each_way() {
    let hub = StandIn::new();
    hub.create("lab/data", true, "t1");
    let cache = tempfile::tempdir().unwrap();
    let r = repo(&hub, "lab/data", Some("t1")).cached(cache.path());
    assert_eq!(r.info().unwrap().role, None);
    r.mark(Role::Data).unwrap();
    r.mark(Role::Data).unwrap();
    assert!(r.mark(Role::Templates).unwrap_err().to_string().contains("holds data"));

    let (a, b) = (entry("e1", "pc-a", "start"), entry("e2", "pc-b", "fix"));
    let there = data::fetch(&r).unwrap();
    let (n, there) = data::push(&r, &there, &push("g1", std::slice::from_ref(&a)), "one").unwrap();
    assert_eq!((n, there.entries["g1"].len()), (1, 1));
    // The same again: nothing is pushed, no commit is made.
    let before = hub.commits("lab/data");
    assert_eq!(data::push(&r, &there, &push("g1", std::slice::from_ref(&a)), "again").unwrap().0, 0);
    assert_eq!(hub.commits("lab/data"), before);
    // One more, by another computer: its own file, the first one untouched.
    let first = hub.files("lab/data")["graphs/g1/pc-a.jsonl"].clone();
    let (n, _) = data::push(&r, &there, &push("g1", &[a.clone(), b.clone()]), "two").unwrap();
    let files = hub.files("lab/data");
    assert_eq!((n, &files["graphs/g1/pc-a.jsonl"], files["graphs/g1/pc-b.jsonl"].lines().count()), (1, &first, 1));
    // What was read (or written) before isn't read again.
    hub.log();
    let there = data::fetch(&r).unwrap();
    assert_eq!(there.entries["g1"], [a.clone(), b]);
    assert!(!hub.log().iter().any(|l| l.contains("blobs")));
    // Someone edited an entry on github.com: refused, by name, and nothing is pushed over it.
    hub.edit("lab/data", "graphs/g1/pc-a.jsonl", &first.replace("start", "stop"));
    let there = data::fetch(&r).unwrap();
    assert!(data::push(&r, &there, &push("g1", &[a]), "x").unwrap_err().to_string().contains("Entry e1 is not the same"));
    hub.edit("lab/data", "graphs/g1/pc-a.jsonl", "nonsense\n");
    assert!(data::fetch(&r).unwrap_err().to_string().contains("graphs/g1/pc-a.jsonl is damaged"));
}

#[test]
fn a_push_never_covers_another_one() {
    let hub = StandIn::new();
    hub.create("lab/data", true, "t1");
    let r = repo(&hub, "lab/data", Some("t1"));
    r.mark(Role::Data).unwrap();
    let seen_by_both = data::fetch(&r).unwrap();
    data::push(&r, &seen_by_both, &push("g1", &[entry("e1", "pc-a", "a")]), "a").unwrap();
    // The second one saw the repository before that: it has to look again.
    let late = push("g1", &[entry("e2", "pc-a", "b")]);
    assert!(matches!(data::push(&r, &seen_by_both, &late, "b"), Err(Error::Moved)));
    let now = data::fetch(&r).unwrap();
    data::push(&r, &now, &late, "b").unwrap();
    assert_eq!(hub.files("lab/data")["graphs/g1/pc-a.jsonl"].lines().count(), 2);
}

#[test]
fn codes_are_looked_up_with_one_small_file() {
    let hub = StandIn::new();
    hub.create("lab/data", true, "t1");
    let r = repo(&hub, "lab/data", Some("t1"));
    r.mark(Role::Data).unwrap();
    let slide = |stain: &str| Some(Item { what: "slide".into(), code: "SL-0004".into(), label: stain.into(), ..Default::default() });
    let mut p = Push::default();
    p.sample("SL-0004", "g1", "n1", "HSV", slide("none"));
    p.sample("SL-0004", "g2", "n2", "Zika", slide("other"));
    let (_, there) = data::push(&r, &data::fetch(&r).unwrap(), &p, "x").unwrap();
    hub.log();
    let found = data::look_up(&r, " sl-0004 ").unwrap();
    assert_eq!(found.iter().map(|k| k.study.as_str()).collect::<Vec<_>>(), ["HSV", "Zika"]);
    assert_eq!(hub.log().len(), 1);
    // Stained since; the other one was taken back.
    let mut p = Push::default();
    p.sample("SL-0004", "g1", "n1", "HSV", slide("SOX2"));
    p.sample("SL-0004", "g2", "n2", "Zika", None);
    data::push(&r, &there, &p, "y").unwrap();
    let found = data::look_up(&r, "SL-0004").unwrap();
    assert_eq!((found.len(), found[0].item.label.as_str()), (1, "SOX2"));
    assert!(data::look_up(&r, "SL-0099").unwrap().is_empty());
    assert!(data::look_up(&r, "../../x").is_err());
}

#[test]
fn what_goes_wrong_is_said_in_words() {
    let hub = StandIn::new();
    hub.create("lab/data", true, "t1");
    hub.create("lab/open", false, "t2");
    hub.read_only("lab/data", "t3");
    repo(&hub, "lab/data", Some("t1")).mark(Role::Data).unwrap();
    let said = |r: Repo| r.mark(Role::Data).unwrap_err().to_string();
    assert!(matches!(repo(&hub, "lab/data", None).info(), Err(Error::Missing)));
    assert!(repo(&hub, "lab/data", Some("old")).info().unwrap_err().to_string().contains("expired or revoked"));
    assert!(said(repo(&hub, "lab/open", None)).contains("Contents: Read and write"));
    // A public one can be read by anyone; a token that only reads can't save.
    repo(&hub, "lab/open", Some("t2")).mark(Role::Modules).unwrap();
    let open = repo(&hub, "lab/open", None);
    assert_eq!((open.info().unwrap().private, open.info().unwrap().role), (false, Some(Role::Modules)));
    let reader = repo(&hub, "lab/data", Some("t3"));
    let there = data::fetch(&reader).unwrap();
    let e = data::push(&reader, &there, &push("g", &[entry("e", "pc", "x")]), "x").unwrap_err();
    assert!(e.to_string().contains("can't do this in lab/data"), "{e}");
    hub.offline(true);
    assert!(matches!(open.info(), Err(Error::Offline(_))));
    // LabelForge's own repositories are read as what they are.
    hub.offline(false);
    hub.create("lab/old", false, "t4");
    hub.edit("lab/old", ".labelforge", r#"{ "labelforge": 1, "holds": "conditions" }"#);
    assert_eq!(repo(&hub, "lab/old", None).info().unwrap().role, Some(Role::Modules));
}

#[test]
fn files_changed_on_one_side_go_to_the_other() {
    let hub = StandIn::new();
    hub.create("lab/modules", false, "t1");
    let r = repo(&hub, "lab/modules", Some("t1"));
    r.mark(Role::Modules).unwrap();
    let wanted = |p: &str| p.starts_with("conditions/");
    let mut here: files::Files = [("conditions/a.json", "1"), ("conditions/b.json", "1")].map(|(p, t)| (p.into(), t.into())).into();
    let there = r.snapshot().unwrap();
    let c = files::compare(&here, &there, &Default::default(), wanted);
    assert_eq!((c.push.len(), c.pull.len(), c.both.len()), (2, 0, 0));
    let there = files::save(&r, &there, here.clone(), "x").unwrap();
    let last = files::agreed(&Default::default(), &here, &there);
    // a changes there, b here, c is new there, and then a on both sides.
    hub.edit("lab/modules", "conditions/a.json", "2");
    hub.edit("lab/modules", "conditions/c.json", "1");
    here.insert("conditions/b.json".into(), "3".into());
    let there = r.snapshot().unwrap();
    let c = files::compare(&here, &there, &last, wanted);
    assert_eq!(
        (c.pull.as_slice(), c.push.as_slice()),
        (["conditions/a.json".into(), "conditions/c.json".into()].as_slice(), ["conditions/b.json".into()].as_slice())
    );
    assert_eq!(files::read(&r, &there, &c.pull).unwrap()["conditions/a.json"], "2");
    here.insert("conditions/a.json".into(), "4".into());
    assert_eq!(files::compare(&here, &there, &last, wanted).both, ["conditions/a.json"]);
    // Deleted here: it stays there, and doesn't come back.
    here.remove("conditions/b.json");
    here.remove("conditions/a.json");
    let last = files::agreed(&last, &files::read(&r, &there, &c.pull).unwrap(), &there);
    assert_eq!(files::compare(&here, &there, &last, wanted), Default::default());
}

/// A file read at one commit, and the commit that last changed a folder: what pinning an analysis rests on.
#[test]
fn a_file_can_be_read_at_the_commit_it_was_pinned_to() {
    let hub = StandIn::new();
    hub.create("lab/modules", false, "t1");
    let r = repo(&hub, "lab/modules", Some("t1"));

    // Nothing in it yet: there is no commit to pin to, and that is said rather than guessed at.
    assert_eq!(r.latest("").unwrap(), None);
    assert_eq!(r.file_at("plugins/qpcr/plugin.yaml", "main").unwrap(), None);
    r.mark(Role::Modules).unwrap();

    let save = |path: &str, text: &str, message: &str| {
        let there = r.snapshot().unwrap();
        r.commit(&there, &[(path.to_string(), Some(text.to_string()))].into(), message).unwrap()
    };
    let first = save("plugins/qpcr/plugin.yaml", "id: qpcr\nversion: 1\n", "qpcr");
    let one = first.head().to_string();
    assert_eq!(r.latest("plugins/qpcr").unwrap().as_deref(), Some(one.as_str()));

    // Another analysis: the first one's newest commit doesn't move, because nothing of it changed.
    save("plugins/bca/plugin.yaml", "id: bca\nversion: 1\n", "bca");
    assert_eq!(r.latest("plugins/qpcr").unwrap().as_deref(), Some(one.as_str()), "qpcr is where it was");
    let two = r.latest("plugins/bca").unwrap().unwrap();
    assert_ne!(two, one);

    // Now the first one changes: its newest commit moves, and the old one still reads as it was.
    let after = save("plugins/qpcr/plugin.yaml", "id: qpcr\nversion: 2\n", "qpcr again");
    let three = after.head().to_string();
    assert_ne!(three, one);
    assert_eq!(r.latest("plugins/qpcr").unwrap().as_deref(), Some(three.as_str()));
    let then = r.file_at("plugins/qpcr/plugin.yaml", &one).unwrap().unwrap();
    let now = r.file_at("plugins/qpcr/plugin.yaml", &three).unwrap().unwrap();
    assert_eq!(String::from_utf8(then).unwrap(), "id: qpcr\nversion: 1\n", "pinned to the commit, not to the name");
    assert_eq!(String::from_utf8(now).unwrap(), "id: qpcr\nversion: 2\n");

    // The files as they were at a commit, which is how a pinned folder is read whole.
    let was = r.snapshot_at(&one).unwrap();
    assert_eq!(was.files.keys().cloned().collect::<Vec<_>>(), [".labdomain", "plugins/qpcr/plugin.yaml"]);
    assert_eq!(was.head(), one);
    let now = r.snapshot_at(&three).unwrap();
    assert_eq!(now.files.len(), 3, "bca came later: {:?}", now.files.keys().collect::<Vec<_>>());

    // A commit that isn't there, and a file that isn't in that commit.
    assert!(r.file_at("plugins/qpcr/plugin.yaml", "0000000").unwrap().is_none());
    assert!(r.file_at("plugins/bca/plugin.yaml", &one).unwrap().is_none(), "bca was not there yet");
}
