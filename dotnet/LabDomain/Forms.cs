// What a program asks a person, so that a condition written in one is rendered by another.
//
// The types, their defaults and what they write come from schema/forms.json by way of
// tools/generate.py, and live in Forms.Generated.cs. What is here is what the generator
// deliberately does not write: how a choice is read and written, what a field is called, what goes
// before a value, and the line-per-question form the test vectors check.
//
// These are the names a lab's own conditions/*.json already use, which is why they are camelCase
// while the rest of labdomain is snake_case. AllowCustom starting true is the setting all of this
// exists for: a condition that does not mention it takes a typed value, the language would default
// it to false, and a binding that got it wrong would render the same condition differently with
// nothing in the file to say which was right.

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LabDomain;

/// <summary>What a sheet may be carrying.</summary>
public static class SheetKinds
{
    public const string Conditions = "conditions";
}

/// <summary>
/// Reads a choice either way a lab's files write it, and writes it back the way it came.
/// <para>
/// "SOX2" on its own, or { "value": "Vehicle", "short": "Veh" } where a label has no room for the
/// whole of it. Most of a lab's options are bare strings, so turning them all into objects on save
/// would rewrite every file the first time a program touched it.
/// </para>
/// </summary>
internal sealed class ChoiceConverter : JsonConverter<Choice>
{
    public override Choice Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String) return new Choice { Value = reader.GetString() ?? "" };
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;
        return new Choice
        {
            Value = root.TryGetProperty("value", out var v) ? v.GetString() ?? "" : "",
            Short = root.TryGetProperty("short", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null,
        };
    }

    public override void Write(Utf8JsonWriter writer, Choice value, JsonSerializerOptions options)
    {
        if (string.IsNullOrEmpty(value.Short)) { writer.WriteStringValue(value.Value); return; }
        writer.WriteStartObject();
        writer.WriteString("value", value.Value);
        writer.WriteString("short", value.Short);
        writer.WriteEndObject();
    }
}

public sealed partial class Choice
{
    public Choice() { }

    /// <summary>One option, with the short form a narrow label falls back to.</summary>
    public Choice(string value, string? shortForm = null)
    {
        Value = value;
        Short = shortForm;
    }

    /// <summary>What to print where there is no room for the whole of it.</summary>
    public string Briefly() => string.IsNullOrEmpty(Short) ? Value : Short!;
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
        detail ? DetailPrefix ?? Prefix ?? "" : Prefix ?? "";
}

public sealed partial class Condition
{
    /// <summary>What goes before its value: in full where there is room, else the short form.</summary>
    public string Before(bool detail = false) =>
        detail ? DetailPrefix ?? Prefix ?? "" : Prefix ?? "";

    /// <summary>Whether it asks one question of its own rather than a list of them.</summary>
    public bool AsksOne() => Fields.Count == 0;
}

public sealed partial class Sheet
{
    /// <summary>
    /// What every binding must say about this sheet, a line per question.
    /// <para>
    /// Agreeing on the parse is not enough: two bindings can read the same file and still disagree
    /// about what a field is called or whether a dropdown takes a typed value.
    /// </para>
    /// </summary>
    public string AsLines()
    {
        static string Dash(string s) => s.Length == 0 ? "-" : s;
        static string Yes(bool b) => b ? "true" : "false";

        var out_ = new StringBuilder();
        foreach (var c in Conditions)
        {
            out_.Append($"{c.Id} {c.Name} {c.Kind}\n");
            if (c.AsksOne())
            {
                // Its one question lives on the condition itself. Without a line for it, a third of
                // a lab's conditions would pass through this check unexamined.
                out_.Append(
                    $"  {c.Id}.(value)\t{c.Input}\t{c.Name}\t" +
                    $"{Dash(c.Before(false))}\t{Dash(c.Before(true))}\t{Yes(c.AllowCustom)}\t{Yes(c.Required)}\n");
            }
            foreach (var f in c.Fields)
            {
                out_.Append(
                    $"  {c.Id}.{f.Key}\t{f.Type}\t{f.Naming()}\t" +
                    $"{Dash(f.Before(false))}\t{Dash(f.Before(true))}\t{Yes(f.AllowCustom)}\t{Yes(f.Required)}\n");
            }
        }
        return out_.ToString();
    }
}
