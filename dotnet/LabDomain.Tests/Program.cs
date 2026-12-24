// Run with `dotnet run`. The files in test-vectors/ are read alike by every version of labdomain.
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

Test("reads and writes the test vectors", () =>
{
    var files = Directory.GetFiles(dir, "*.json");
    True(files.Length >= 2, "no vectors");
    foreach (var f in files)
    {
        var doc = Doc.Read(File.ReadAllText(Path.ChangeExtension(f, ".txt")));
        var want = JsonNode.Parse(File.ReadAllText(f));
        True(JsonNode.DeepEquals(JsonNode.Parse(doc.ToJson()), want), $"{Path.GetFileName(f)} reads as\n{doc.ToJson()}");
        True(JsonNode.DeepEquals(JsonNode.Parse(Doc.Read(doc.Code()).ToJson()), want), $"{Path.GetFileName(f)} written and read again");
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

Console.WriteLine(failed == 0 ? "all passed" : $"{failed} failed");
return failed;
