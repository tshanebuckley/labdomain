using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace LabDomain;

/// <summary>What a field asks for. Every binding renders every one of these (SPEC.md, "Forms").</summary>
public static class FieldKinds
{
    public const string Text = "text";
    public const string Dropdown = "dropdown";
    public const string Number = "number";
    public const string Date = "date";
    /// <summary>Several records, each following another condition.</summary>
    public const string Items = "items";
}

/// <summary>Whether one answer covers a whole batch, or each thing in it gets its own.</summary>
public static class Multiplicity
{
    /// <summary>One value for the lot.</summary>
    public const string Batch = "batch";
    /// <summary>A value each, which multiplies a batch of labels: six wells by four treatments is twenty-four.</summary>
    public const string Every = "every";
}

/// <summary>One of the things there is to pick.</summary>
public sealed class Choice
{
    [JsonPropertyName("value")] public string Value { get; set; } = "";
    /// <summary>For a label with no room for the whole of it.</summary>
    [JsonPropertyName("short")] public string? Short { get; set; }
}

/// <summary>One question a program asks a person.</summary>
public sealed class Field
{
    /// <summary>Settings this version doesn't know (from a newer program): kept as they are, and handed on.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    [JsonPropertyName("key")] public string Key { get; set; } = "";
    /// <summary>What people call it. Unset: <see cref="Naming"/> makes one from the key.</summary>
    [JsonPropertyName("label")] public string? Label { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; } = FieldKinds.Text;
    /// <summary>The grey line under it.</summary>
    [JsonPropertyName("about")] public string About { get; set; } = "";
    [JsonPropertyName("options")] public List<Choice> Options { get; set; } = [];

    /// <summary>
    /// May a value be typed that isn't among the options? True where the form doesn't say.
    ///
    /// Written out rather than left to the language's default, which would be false. A form that
    /// doesn't mention it means true, so a binding that defaulted the other way would render the
    /// same form differently with nothing in the file to say which was right. The Rust side had
    /// exactly that bug; the test vector is what caught it.
    /// </summary>
    [JsonPropertyName("open")] public bool Open { get; set; } = true;

    [JsonPropertyName("needed")] public bool Needed { get; set; }
    /// <summary>The most characters allowed.</summary>
    [JsonPropertyName("longest")] public int? Longest { get; set; }
    /// <summary>Printed before the value on a label: <c>d</c> makes <c>d45</c>.</summary>
    [JsonPropertyName("before")] public string? BeforeShort { get; set; }
    /// <summary>Printed before it where there is room, as in a QR code. Unset: whatever <see cref="BeforeShort"/> is.</summary>
    [JsonPropertyName("before_detail")] public string? BeforeFull { get; set; }
    /// <summary>What people call it where there is room for more.</summary>
    [JsonPropertyName("label_detail")] public string? LabelDetail { get; set; }
    /// <summary>What the number is in.</summary>
    [JsonPropertyName("units")] public List<Choice> Units { get; set; } = [];
    /// <summary>What goes between a number and its unit.</summary>
    [JsonPropertyName("unit_apart")] public string UnitApart { get; set; } = "";
    /// <summary>Must each value differ from the others?</summary>
    [JsonPropertyName("once")] public bool Once { get; set; }
    /// <summary><see cref="FieldKinds.Items"/>: the condition each record follows.</summary>
    [JsonPropertyName("of")] public string? Of { get; set; }
    [JsonPropertyName("fewest")] public int? Fewest { get; set; }
    [JsonPropertyName("most")] public int? Most { get; set; }
    /// <summary>What it starts as. A date may say <c>today</c>.</summary>
    [JsonPropertyName("start")] public string? Start { get; set; }

    /// <summary>What to call it on screen: what people call it, else its key tidied into words.</summary>
    public string Naming()
    {
        if (!string.IsNullOrEmpty(Label)) return Label;
        var words = Key.Replace('_', ' ').Replace('-', ' ');
        return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>What goes before a value: in full where there is room, else the short form.</summary>
    public string Before(bool detail = false) =>
        detail ? BeforeFull ?? BeforeShort ?? "" : BeforeShort ?? "";
}

/// <summary>Something a lab records about what it's working with: a medium, a stain, an age.</summary>
public sealed class Condition
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("about")] public string About { get; set; } = "";
    /// <summary><see cref="Multiplicity.Batch"/> or <see cref="Multiplicity.Every"/>.</summary>
    [JsonPropertyName("each")] public string Each { get; set; } = Multiplicity.Batch;
    [JsonPropertyName("fields")] public List<Field> Fields { get; set; } = [];
    /// <summary>The version of this condition's own shape, counting from 1.</summary>
    [JsonPropertyName("since")] public int? Since { get; set; }
}

/// <summary>A file of conditions: what one program asks, for another to render.</summary>
public sealed class Sheet
{
    /// <summary>The kind of a file that carries conditions.</summary>
    public const string Conditions = "conditions";

    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    [JsonPropertyName("lab")] public int Lab { get; set; } = Doc.Version;
    [JsonPropertyName("kind")] public string Kind { get; set; } = Conditions;
    [JsonPropertyName("from")] public string From { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("conditions")] public List<Condition> Conditions_ { get; set; } = [];

    /// <summary>
    /// What every binding must say about this sheet, a line per field.
    ///
    /// Checked against <c>test-vectors/forms.lines</c>. Agreeing on the parse isn't enough: two
    /// bindings can read one file and still disagree about what a field is called or whether a
    /// dropdown takes a typed value, and nothing in the file would say which was right.
    /// </summary>
    public string AsLines()
    {
        var out_ = new StringBuilder();
        foreach (var c in Conditions_)
        {
            out_.Append($"{c.Id} {c.Name} {c.Each}\n");
            foreach (var f in c.Fields)
            {
                var before = f.Before() is "" ? "-" : f.Before();
                var full = f.Before(true) is "" ? "-" : f.Before(true);
                var open = f.Open ? "true" : "false";
                var needed = f.Needed ? "true" : "false";
                out_.Append($"  {c.Id}.{f.Key}\t{f.Kind}\t{f.Naming()}\t{before}\t{full}\t{open}\t{needed}\n");
            }
        }
        return out_.ToString();
    }
}
