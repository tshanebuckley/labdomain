// Run with `dotnet run`. The files in test-vectors/ are read alike by every version of labdomain.
using System.Text.Json;
using System.Text.Json.Nodes;
using LabDomain;
using LabDomain.GitHub;

int failed = 0;
void Test(string name, Action body)
{
    try { body(); Console.WriteLine($"  PASS  {name}"); }
    catch (Exception e) { failed++; Console.WriteLine($"  FAIL  {name}\n        {e.Message}"); }
}
void True(bool ok, string what) { if (!ok) throw new Exception(what); }
string Why(string text) { try { Doc.Read(text); return ""; } catch (LabDomainException e) { return e.Message; } }

var dir = Path.Combine(AppContext.BaseDirectory, "test-vectors");
var slides = Doc.Read(File.ReadAllText(Path.Combine(dir, "slides.txt")));

// The vectors say what the numbers are, not how they are spelled. A storage temperature is a float
// everywhere, and Rust writes it -80.0, while .NET writes the same double -80: both are that number.
// JsonNode.DeepEquals compares how a number is written, and whether it forgives this has changed
// between .NET 10 patch releases, so numbers are compared as numbers here and the rest as it stands.
bool Same(JsonNode? a, JsonNode? b)
{
    if (a is null || b is null) return a is null && b is null;
    if (a is JsonObject x && b is JsonObject y)
        return x.Count == y.Count && x.All(p => y.ContainsKey(p.Key) && Same(p.Value, y[p.Key]));
    if (a is JsonArray i && b is JsonArray j)
        return i.Count == j.Count && i.Zip(j).All(p => Same(p.First, p.Second));
    if (a is JsonValue u && b is JsonValue v && u.GetValueKind() == JsonValueKind.Number && v.GetValueKind() == JsonValueKind.Number)
        return u.GetValue<double>() == v.GetValue<double>();
    return JsonNode.DeepEquals(a, b);
}

Test("a carried document is named alike in every binding", () =>
{
    // The name lives in labdomain so that programs sharing this vocabulary agree on it without agreeing
    // anything with each other. test-vectors/link.json is what every binding is checked against.
    var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors", "link.json"));
    var want = JsonNode.Parse(text)!;
    True((string?)want["kind"] == Doc.LinkKind, $"kind: {want["kind"]} vs {Doc.LinkKind}");
    True((string?)want["field"] == Doc.LinkField, $"field: {want["field"]} vs {Doc.LinkField}");
    True(Doc.LinkKind.StartsWith("labdomain."), "it names the document, not the link");
});

Test("a number is the same number however it is written", () =>
{
    True(Same(JsonNode.Parse("-80"), JsonNode.Parse("-80.0")), "-80 and -80.0");
    True(Same(JsonNode.Parse("""{"a":[1,{"b":2.0}]}"""), JsonNode.Parse("""{"a":[1.0,{"b":2}]}""")), "nested");
    True(!Same(JsonNode.Parse("-80"), JsonNode.Parse("-81")), "but not a different number");
    True(!Same(JsonNode.Parse("""{"a":1}"""), JsonNode.Parse("""{"a":1,"b":2}""")), "nor a missing key");
    True(!Same(JsonNode.Parse("\"1\""), JsonNode.Parse("1")), "nor a string for a number");
});

Test("reads and writes the test vectors", () =>
{
    // A .json with no .txt beside it is some other fixture, not a document vector.
    var files = Directory.GetFiles(dir, "*.json").Where(f => File.Exists(Path.ChangeExtension(f, ".txt"))).ToArray();
    True(files.Length >= 2, "no vectors");
    foreach (var f in files)
    {
        var doc = Doc.Read(File.ReadAllText(Path.ChangeExtension(f, ".txt")));
        var want = JsonNode.Parse(File.ReadAllText(f));
        True(Same(JsonNode.Parse(doc.ToJson()), want), $"{Path.GetFileName(f)} reads as\n{doc.ToJson()}");
        True(Same(JsonNode.Parse(Doc.Read(doc.Code()).ToJson()), want), $"{Path.GetFileName(f)} written and read again");
    }
});

Test("says what is wrong with a code", () =>
{
    var good = slides.Code();
    True(Why("LabelForge slide").Contains("not a labdomain"), "another code");
    True(Why(good.TrimEnd(':')).Contains("cut off"), "cut off");
    for (var i = Doc.Prefix.Length; i < good.Length - 1; i += 37)
        True(Why(good[..i] + (good[i] == 'A' ? 'B' : 'A') + good[(i + 1)..]).Contains("damaged"), $"damaged at {i}");
    slides.Lab = 2;
    True(Why(slides.Code()).Contains("newer"), "newer");
    slides.Lab = 1;
    True(Why("  " + good + "\r\n") == "", "spaces around it");
});

Test("parts go together in any order", () =>
{
    Doc Part(int n, int of, string job) => new() { Kind = Doc.Labels, Job = job, Part = new[] { n, of }, Items = { new Item { Code = $"T{n}" } } };
    var parts = new Parts();
    True(parts.Add(Part(1, 2, "other")) is null, "one of two");
    True(parts.Add(Part(3, 3, "a")) is null && parts.Have == 1 && parts.Of == 3, "another job starts over");
    True(parts.Add(Part(3, 3, "a")) is null && parts.Have == 1, "the same one twice");
    True(parts.Add(Part(1, 3, "a")) is null, "two of three");
    var whole = parts.Add(Part(2, 3, "a"));
    True(whole is { Part: null } && string.Join(" ", whole.Items.Select(i => i.Code)) == "T1 T2 T3", "whole");
    True(parts.Add(slides) == slides, "a job in one code");
});

Test("days", () => True(Item.Day("2026-12-24T14:30") == new DateTime(2026, 12, 24) && Item.Day("soon") is null && Item.Day(null) is null, "day"));

// The Rust library, against the stand-in for GitHub; both are built by cargo.
var rust = Path.Combine(AppContext.BaseDirectory, "../../../../../rust/target/debug");
var hub = Path.Combine(rust, "examples", OperatingSystem.IsWindows() ? "stand_in.exe" : "stand_in");
var lib = new[] { "liblabdomain.so", "liblabdomain.dylib", "labdomain.dll" }.Select(n => Path.Combine(rust, n)).FirstOrDefault(File.Exists);
if (File.Exists(hub) && lib is not null)
{
    System.Runtime.InteropServices.NativeLibrary.SetDllImportResolver(typeof(Repository).Assembly,
        (name, _, _) => name == "labdomain" ? System.Runtime.InteropServices.NativeLibrary.Load(Path.GetFullPath(lib)) : IntPtr.Zero);
    using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(hub) { RedirectStandardInput = true, RedirectStandardOutput = true })!;
    var api = p.StandardOutput.ReadLine()!;
    Test("GitHub, through the Rust library", () =>
    {
        var data = new Repository("lab/data", "tok", Api: api);
        True(data.InfoAsync().Result is { Private: true, Role: Role.Data }, "info");
        var known = data.LookUpAsync("SL-A0004").Result.Single();
        True(known.Study == "HSV-1 in organoids" && known.Item.Code == "SL-A0004", "look up");
        True(!data.ToString().Contains("tok"), "the token is not shown");
        var open = new Repository("lab/open", "tok", Api: api);
        True(open.MarkAsync(Role.Templates).Result.Role == Role.Templates, "mark");
        var none = new Dictionary<string, string?> { ["templates/a.json"] = null };
        var one = open.SaveAsync(new Dictionary<string, string?> { ["templates/a.json"] = "1 µM" }, "one", none).Result;
        True(one["templates/a.json"] == Repository.Hash("1 µM"), "hash");
        try { open.SaveAsync(new Dictionary<string, string?> { ["templates/a.json"] = "2" }, "two", none).GetAwaiter().GetResult(); True(false, "covered a change"); }
        catch (GitHubException e) { True(e.Changed, e.Message); }
        True(new Repository("lab/open", Api: api).FileAsync("templates/a.json").Result == "1 µM", "read");
        try { new Repository("lab/data", Api: api).InfoAsync().GetAwaiter().GetResult(); True(false, "private"); }
        catch (GitHubException e) { True(e.Missing, e.Message); }
        True(Repository.ReadName("github.com/me/x.git") == "me/x" && Repository.TokenPage("LabelForge", "me/x").Contains("target_name=me"), "names");
    });
    p.StandardInput.WriteLine();
}
else Console.WriteLine("  SKIP  GitHub (cargo build --workspace --examples --features stand-in, in rust/)");


// Conditions: every binding must say the same thing about the same sheet, not merely parse it.
Test("the shared sheet reads the same way", () =>
{
    var sheet = JsonSerializer.Deserialize<Sheet>(File.ReadAllText(Path.Combine(dir, "forms.json")))!;
    var want = File.ReadAllText(Path.Combine(dir, "forms.lines")).Replace("\r\n", "\n");
    True(sheet.AsLines() == want, $"what this binding makes of the sheet is not what the vector says:\n{sheet.AsLines()}");
});

Test("a field that says nothing means what the contract says", () =>
{
    // A dropdown that does not mention allowCustom takes a typed value. The language would default
    // it to false, which is why the schema writes it out.
    var bare = JsonSerializer.Deserialize<Field>("""{"key":"buffer","type":"dropdown"}""")!;
    True(bare.AllowCustom, "a dropdown takes a typed value unless the condition says otherwise");
    True(!bare.Required, "and a field is not required unless it says so");
    True(bare.Naming() == "Buffer", "what it is called comes from its key");

    // The same setting means the other thing one level up: a condition is answered unless it says
    // otherwise. Reading one's default for the other silently inverts it.
    var c = JsonSerializer.Deserialize<Condition>("""{"id":"medium","name":"Medium"}""")!;
    True(c.Required, "a condition is answered unless it says otherwise");
});

Test("an option is read however the file wrote it", () =>
{
    // Most of a lab's options are bare strings; only the ones needing a short form are objects.
    var both = JsonSerializer.Deserialize<List<Choice>>("""["SOX2",{"value":"Vehicle","short":"Veh"}]""")!;
    True(both[0].Value == "SOX2" && both[0].Short is null, "a bare string is a value with no short form");
    True(both[1].Briefly() == "Veh", "and an object keeps its short form");
    // And back out the way it came, or every file would be rewritten the first time it was touched.
    True(JsonSerializer.Serialize(both) == """["SOX2",{"value":"Vehicle","short":"Veh"}]""", "round trip");
});

Test("a condition with no fields still says what it asks", () =>
{
    // organoid_age is one, and so is every other single-value condition.
    var sheet = JsonSerializer.Deserialize<Sheet>(File.ReadAllText(Path.Combine(dir, "forms.json")))!;
    var age = sheet.Conditions[^1];
    True(age.AsksOne(), "it asks one question, not a list of them");
    True(age.Input == ConditionInputs.Number, $"how it is answered: {age.Input}");
    True(age.Before(true) == "day ", $"what goes before it in full: {age.Before(true)}");
});

Test("a setting a reader does not know is handed on", () =>
{
    var newer = """{"key":"days","type":"number","sideways":true}""";
    var field = JsonSerializer.Deserialize<Field>(newer)!;
    var back = JsonSerializer.Serialize(field);
    True(back.Contains("sideways"), $"what a newer program wrote was dropped: {back}");
});

// Lineage is a list of codes, not a line of text. It was Details["From"] until labdomain 1: the
// codes joined with commas, a well joined to its code with a space, so "P-0001 A5" and a code
// containing a space read alike. LabelForge matched the name "From" out of that bag to print it.
Test("what a thing was made from is a list of codes", () =>
{
    var doc = Doc.Read(File.ReadAllText(Path.Combine(dir, "tubes.txt")));
    var items = doc.Items!;

    var one = items[0].MadeFrom!;
    True(one.Count == 1, "one source");
    True(one[0].Code == "P-0001" && one[0].Well == "A5" && one[0].Taken == 50000, "its code, well and how many were taken");
    True(one[0].Named() == "P-0001 A5", "what to print for it");

    // Several sources stay several, which the joined string could not promise.
    var two = items[1].MadeFrom!.Select(s => s.Named()).ToList();
    True(two.SequenceEqual(new[] { "P-0001 A6", "P-0002 B1" }), $"two sources, got {string.Join(" / ", two)}");

    // And nothing is left behind in the bag it used to travel in.
    True(items.All(i => i.Details?.ContainsKey("From") != true), "the old text key is gone");
});

// A count is int on both sides, required or not. It was uint for a required count and int? for an
// optional one, so every call site that touched both had to cast one way or the other.
Test("a count is an int whether or not it is optional", () =>
{
    var f = JsonSerializer.Deserialize<Field>("""{"key":"stains","type":"items","minItems":1,"maxItems":3}""")!;
    int fewest = f.MinItems;          // no cast
    int? most = f.MaxItems;           // and the same type either way
    True(fewest == 1 && most == 3, $"read {fewest} and {most}");
    var c = JsonSerializer.Deserialize<Condition>("""{"id":"x","name":"X","schemaVersion":2}""")!;
    int version = c.SchemaVersion;
    True(version == 2, $"a condition's own version: {version}");
});

Test("an option can be made in one line", () =>
{
    // Writing out Value and Short for every known option is what this spares.
    var bare = new Choice("SOX2");
    var withShort = new Choice("Vehicle", "Veh");
    True(bare.Value == "SOX2" && bare.Short is null, "a value on its own");
    True(withShort.Briefly() == "Veh", "and one with a short form");
    True(JsonSerializer.Serialize(new List<Choice> { bare, withShort })
         == """["SOX2",{"value":"Vehicle","short":"Veh"}]""", "each still writes the way it reads");
});

Console.WriteLine(failed == 0 ? "all passed" : $"{failed} failed");
return failed;
