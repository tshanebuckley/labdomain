// Written by tools/generate.py from schema/forms.json. Do not edit; edit the schema.
//
// Every class here is partial; the hand-written half is in Forms.cs.

// Roslyn treats a file named *.Generated.cs as auto-generated and will not infer the project's
// nullable setting for it, so it is stated here.
#nullable enable

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace LabDomain;

/// <summary>Whether each value makes its own labels, or one value covers the batch.</summary>
public static class ConditionKinds
{
    /// <summary>A list of values; every value produces its own labels.</summary>
    public const string Set = "set";
    /// <summary>One value for the whole batch.</summary>
    public const string Single = "single";
}

/// <summary>How a condition with no fields is answered.</summary>
public static class ConditionInputs
{
    /// <summary>Typed; options are offered as suggestions.</summary>
    public const string Text = "text";
    /// <summary>Picked from the options; typed only if allowCustom.</summary>
    public const string Dropdown = "dropdown";
    /// <summary>A number, printed with its prefix.</summary>
    public const string Number = "number";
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

    /// <summary>The version of this condition's own shape.</summary>
    [JsonPropertyName("schemaVersion")] public uint SchemaVersion { get; set; } = 1;
    /// <summary>What programs call it: medium.</summary>
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    /// <summary>What people call it.</summary>
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    /// <summary>A sentence for whoever fills it in.</summary>
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    /// <summary>Whether each value makes its own labels.</summary>
    [JsonPropertyName("kind")] public string Kind { get; set; } = ConditionKinds.Set;
    /// <summary>With no fields: how the one value is answered.</summary>
    [JsonPropertyName("input")] public string Input { get; set; } = ConditionInputs.Dropdown;
    /// <summary>With no fields: what there is to pick.</summary>
    [JsonPropertyName("options")] public List<Choice> Options { get; set; } = [];
    /// <summary>With no fields: may a value be typed that is not among the options?</summary>
    [JsonPropertyName("allowCustom")] public bool AllowCustom { get; set; } = true;
    /// <summary>What it starts as: a list for a set, a string for a single.</summary>
    [JsonPropertyName("default")] public JsonNode? Default { get; set; }
    /// <summary>With no fields: the most characters allowed.</summary>
    [JsonPropertyName("maxLength")] public int? MaxLength { get; set; }
    /// <summary>Printed before the value on a label: d makes d45.</summary>
    [JsonPropertyName("prefix")] public string? Prefix { get; set; }
    /// <summary>Printed before it where there is room, as in a QR code. Unset: whatever prefix is.</summary>
    [JsonPropertyName("detailPrefix")] public string? DetailPrefix { get; set; }
    /// <summary>Must it be answered? A set needs at least one value.</summary>
    [JsonPropertyName("required")] public bool Required { get; set; } = true;
    /// <summary>What it asks. Empty: it asks the one question described above.</summary>
    [JsonPropertyName("fields")] public List<Field> Fields { get; set; } = [];
    /// <summary>How a record prints: {target}-{color}. Unset: its values joined by spaces.</summary>
    [JsonPropertyName("format")] public string? Format { get; set; }
    /// <summary>The fuller form used in a QR code. Unset: whatever format is.</summary>
    [JsonPropertyName("detailFormat")] public string? DetailFormat { get; set; }
    /// <summary>What goes between records when several print together.</summary>
    [JsonPropertyName("joiner")] public string Joiner { get; set; } = ", ";
    /// <summary>Most values a set may hold.</summary>
    [JsonPropertyName("maxItems")] public int? MaxItems { get; set; }
    /// <summary>Where it comes in the list of conditions that can be applied.</summary>
    [JsonPropertyName("order")] public long Order { get; set; }
    /// <summary>Applying it ends the one before, as a medium replaces a medium.</summary>
    [JsonPropertyName("replaces")] public bool Replaces { get; set; }
}

/// <summary>One question of a condition that asks several.</summary>
public sealed partial class Field
{
    /// <summary>A setting this version has never heard of, kept so that it is handed back rather than dropped.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>What programs call it: target.</summary>
    [JsonPropertyName("key")] public string Key { get; set; } = "";
    /// <summary>What people call it. Unset: the key, tidied.</summary>
    [JsonPropertyName("label")] public string? Label { get; set; }
    /// <summary>What it asks for.</summary>
    [JsonPropertyName("type")] public string Type { get; set; } = FieldKinds.Text;
    /// <summary>The grey line under it.</summary>
    [JsonPropertyName("placeholder")] public string? Placeholder { get; set; }
    /// <summary>What there is to pick, or suggestions for a text field.</summary>
    [JsonPropertyName("options")] public List<Choice> Options { get; set; } = [];
    /// <summary>May a value be typed that is not among the options?</summary>
    [JsonPropertyName("allowCustom")] public bool AllowCustom { get; set; } = true;
    /// <summary>Must it be answered?</summary>
    [JsonPropertyName("required")] public bool Required { get; set; }
    /// <summary>The most characters allowed.</summary>
    [JsonPropertyName("maxLength")] public int? MaxLength { get; set; }
    /// <summary>Printed before the value on a label: 1: makes 1:500.</summary>
    [JsonPropertyName("prefix")] public string? Prefix { get; set; }
    /// <summary>Printed before it in a QR code. Unset: whatever prefix is.</summary>
    [JsonPropertyName("detailPrefix")] public string? DetailPrefix { get; set; }
    /// <summary>How it is tagged in a QR code. Unset: its label. Empty: the value alone.</summary>
    [JsonPropertyName("detailLabel")] public string? DetailLabel { get; set; }
    /// <summary>What the number is in. The first is the default; the chosen one is stored under &lt;key&gt;_unit.</summary>
    [JsonPropertyName("units")] public List<Choice> Units { get; set; } = [];
    /// <summary>What goes between a number and its unit.</summary>
    [JsonPropertyName("unitSeparator")] public string UnitSeparator { get; set; } = "";
    /// <summary>Dates: how it prints on a label. A QR code always uses yyyy-MM-dd.</summary>
    [JsonPropertyName("format")] public string? Format { get; set; }
    /// <summary>Must each value differ from the others?</summary>
    [JsonPropertyName("unique")] public bool Unique { get; set; }
    /// <summary>items: the id of the condition each record follows.</summary>
    [JsonPropertyName("condition")] public string? Condition { get; set; }
    /// <summary>items: fewest records allowed.</summary>
    [JsonPropertyName("minItems")] public uint MinItems { get; set; }
    /// <summary>items: most records allowed.</summary>
    [JsonPropertyName("maxItems")] public int? MaxItems { get; set; }
    /// <summary>What it starts as. A date may say today.</summary>
    [JsonPropertyName("default")] public string? Default { get; set; }
}

/// <summary>One of the things there is to pick.</summary>
[JsonConverter(typeof(ChoiceConverter))]
public sealed partial class Choice
{
    [JsonPropertyName("value")] public string Value { get; set; } = "";
    /// <summary>For a label with no room for the whole of it.</summary>
    [JsonPropertyName("short")] public string? Short { get; set; }
}

/// <summary>Several conditions carried together, for one program to hand to another.</summary>
public sealed partial class Sheet
{
    /// <summary>The version of this vocabulary. A reader refuses a higher one.</summary>
    [JsonPropertyName("lab")] public uint Lab { get; set; }
    /// <summary>What it carries: conditions.</summary>
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    /// <summary>The program that wrote it.</summary>
    [JsonPropertyName("from")] public string From { get; set; } = "";
    /// <summary>For people.</summary>
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("conditions")] public List<Condition> Conditions { get; set; } = [];
}
