//! The stand-in for GitHub as a program, for the tests of the other languages (and to try things out):
//! `cargo run --features stand-in --example stand_in`. It says its address, and has "lab/data" and "lab/open"
//! with the token "tok".

use labdomain::data::{fetch, push, Push};
use labdomain::github::{Repo, Role};
use labdomain::{stand_in::StandIn, Item};

fn main() {
    let hub = StandIn::new();
    hub.create("lab/data", true, "tok");
    hub.create("lab/open", false, "tok");
    let data = Repo::new("lab/data", Some("tok")).unwrap().at(&hub.address);
    data.mark(Role::Data).unwrap();
    let mut p = Push::default();
    let slide = Item { what: "slide".into(), code: "SL-A0004".into(), kind: "Slide".into(), ..Default::default() };
    p.sample("SL-A0004", "g1", "n1", "HSV-1 in organoids", Some(slide));
    push(&data, &fetch(&data).unwrap(), &p, "a slide").unwrap();
    println!("{}", hub.address);
    // Until the one who started it closes its input.
    let _ = std::io::stdin().read_line(&mut String::new());
}
