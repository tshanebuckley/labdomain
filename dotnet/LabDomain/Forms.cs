// What a program asks a person, so that a form written in one is rendered by another.
//
// The types, their defaults and what they write come from schema/forms.json by way of
// tools/generate.py, and live in Forms.Generated.cs. What is here is what the generator
// deliberately does not write: what a field is called, what goes before a value, and the
// line-per-field form the test vectors check.
//
// Open starting true is the setting all of this exists for. A form that does not mention it means
// a dropdown takes a typed value; the language would default it to false, and a binding that got it
// wrong would render the same form differently with nothing in the file to say which was right.
// It went wrong that way once. The schema now says true and all three bindings are written from it.

using System.Text;

namespace LabDomain;

/// <summary>What a sheet may be asking for.</summary>
public static class SheetKinds
{
    public const string Conditions = "conditions";
}

public sealed partial class Field
{
    /// <summary>What to call it on screen: what people call it, else the key tidied into words.</summary>
    public string Naming()
    {
        if (!string.IsNullOrEmpty(Label)) return Label!;
        var words = Key.Replace('_', ' ').Replace('-', ' ');
        return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>What goes before a value: in full where there is room, else the short form.</summary>
    public string Before(bool detail = false) =>
        detail ? BeforeFull ?? BeforeShort ?? "" : BeforeShort ?? "";
}

public sealed partial class Sheet
{
    /// <summary>
    /// What every binding must say about this sheet, a line per field.
    /// <para>
    /// The test vector: <c>&lt;condition&gt;.&lt;key&gt; &lt;kind&gt; &lt;what it is called&gt;
    /// &lt;before&gt; &lt;before in full&gt; &lt;open&gt; &lt;needed&gt;</c>. Agreeing on the parse
    /// is not enough: two bindings can read the same file and still disagree about what a field is
    /// called or whether a dropdown takes a typed value.
    /// </para>
    /// </summary>
    public string AsLines()
    {
        var out_ = new StringBuilder();
        foreach (var c in Conditions)
        {
            out_.Append($"{c.Id} {c.Name} {(c.Each == Multiplicity.Every ? "every" : "batch")}\n");
            foreach (var f in c.Fields)
            {
                var before = f.Before(false);
                var full = f.Before(true);
                out_.Append(
                    $"  {c.Id}.{f.Key}\t{f.Kind}\t{f.Naming()}\t" +
                    $"{(before.Length == 0 ? "-" : before)}\t{(full.Length == 0 ? "-" : full)}\t" +
                    $"{(f.Open ? "true" : "false")}\t{(f.Needed ? "true" : "false")}\n");
            }
        }
        return out_.ToString();
    }
}
