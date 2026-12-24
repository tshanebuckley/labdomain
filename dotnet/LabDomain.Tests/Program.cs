// Run with `dotnet run`. The files in test-vectors/ are read alike by every version of labdomain.
using System.Text.Json.Nodes;
using LabDomain;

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

Console.WriteLine(failed == 0 ? "all passed" : $"{failed} failed");
return failed;
