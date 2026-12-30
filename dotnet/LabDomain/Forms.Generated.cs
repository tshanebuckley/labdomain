// Written by tools/generate.py from schema/forms.json. Do not edit; edit the schema.
//
// Every class here is partial; the hand-written half is in Forms.cs.

// Roslyn treats a file named *.Generated.cs as auto-generated and will not infer the project's
// nullable setting for it, so it is stated here.
#nullable enable

using System.Text.Json;
using System.Text.Json.Serialization;

namespace LabDomain;

/// <summary>Whether one answer covers everything being made, or each thing gets its own.</summary>
public static class Multiplicity
{
    public const string Batch = "batch";
    public const string Every = "every";
}

/// <summary>What a field asks for.</summary>
public static class FieldKinds
{
    public const string Text = "text";
    public const string Dropdown = "dropdown";
    public const string Number = "number";
    public const string Date = "date";
    /// <summary>Several records, each following another condition.</summary>
    public const string Items = "items";
}

/// <summary>Something a lab records about what it is working with: a medium, a stain, an age.</summary>
public sealed partial class Condition
{
    /// <summary>A setting this version has never heard of, kept so that it is handed back rather than dropped.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>What programs call it: medium.</summary>
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>What people call it.</summary>
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    /// <summary>A sentence for whoever fills it in.</summary>
    [JsonPropertyName("about")] public string About { get; set; } = "";
    /// <summary>One value for a whole batch, or a value each.</summary>
    [JsonPropertyName("each")] public string Each { get; set; } = Multiplicity.Batch;
    /// <summary>What it asks. Empty: it asks one unnamed question, which the condition itself describes.</summary>
    [JsonPropertyName("fields")] public List<Field> Fields { get; set; } = [];
    /// <summary>The version of this condition's own shape, counting from 1.</summary>
    [JsonPropertyName("since")] public int? Since { get; set; }
}

/// <summary>One question.</summary>
public sealed partial class Field
{
    /// <summary>A setting this version has never heard of, kept so that it is handed back rather than dropped.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>What programs call it: microscope.</summary>
    [JsonPropertyName("key")] public string Key { get; set; } = "";
    /// <summary>What people call it. Unset: the key, tidied.</summary>
    [JsonPropertyName("label")] public string? Label { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; } = FieldKinds.Text;
    /// <summary>The grey line under it.</summary>
    [JsonPropertyName("about")] public string About { get; set; } = "";
    /// <summary>For a dropdown: what there is to pick.</summary>
    [JsonPropertyName("options")] public List<Choice> Options { get; set; } = [];
    /// <summary>May a value be typed that is not among the options?</summary>
    [JsonPropertyName("open")] public bool Open { get; set; } = true;
    /// <summary>Must it be answered?</summary>
    [JsonPropertyName("needed")] public bool Needed { get; set; }
    /// <summary>The most characters allowed.</summary>
    [JsonPropertyName("longest")] public int? Longest { get; set; }
    /// <summary>Printed before the value on a label: d makes d45.</summary>
    [JsonPropertyName("before")] public string? BeforeShort { get; set; }
    /// <summary>Printed before it where there is room, as in a QR code. Unset: whatever before is.</summary>
    [JsonPropertyName("before_detail")] public string? BeforeFull { get; set; }
    /// <summary>What people call it where there is room for more.</summary>
    [JsonPropertyName("label_detail")] public string? LabelDetail { get; set; }
    /// <summary>What the number is in.</summary>
    [JsonPropertyName("units")] public List<Choice> Units { get; set; } = [];
    /// <summary>What goes between a number and its unit.</summary>
    [JsonPropertyName("unit_apart")] public string UnitApart { get; set; } = "";
    /// <summary>Must each value differ from the others?</summary>
    [JsonPropertyName("once")] public bool Once { get; set; }
    /// <summary>items: the condition each record follows.</summary>
    [JsonPropertyName("of")] public string? Of { get; set; }
    /// <summary>items: how many records are allowed.</summary>
    [JsonPropertyName("fewest")] public int? Fewest { get; set; }
    [JsonPropertyName("most")] public int? Most { get; set; }
    /// <summary>What it starts as. A date may say today.</summary>
    [JsonPropertyName("start")] public string? Start { get; set; }
}

/// <summary>One of the things there is to pick.</summary>
public sealed partial class Choice
{
    /// <summary>A setting this version has never heard of, kept so that it is handed back rather than dropped.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    [JsonPropertyName("value")] public string Value { get; set; } = "";
    /// <summary>For a label with no room for the whole of it.</summary>
    [JsonPropertyName("short")] public string? Short { get; set; }
}

/// <summary>A file of conditions: what one program asks, for another to render.</summary>
public sealed partial class Sheet
{
    /// <summary>A setting this version has never heard of, kept so that it is handed back rather than dropped.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>The version of this vocabulary. A reader refuses a higher one.</summary>
    [JsonPropertyName("lab")] public uint Lab { get; set; }
    /// <summary>What it asks for: conditions.</summary>
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    /// <summary>The program that wrote it.</summary>
    [JsonPropertyName("from")] public string From { get; set; } = "";
    /// <summary>For people.</summary>
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("conditions")] public List<Condition> Conditions { get; set; } = [];
}
