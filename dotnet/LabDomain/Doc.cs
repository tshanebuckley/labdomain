using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace LabDomain;

/// <summary>A text that isn't a labdomain code, or a document that doesn't fit in one, in words for a person.</summary>
public sealed class LabDomainException(string message) : Exception(message);

/// <summary>What one program hands to another (SPEC.md): a kind of request and the slides, tubes... it is about.</summary>
public sealed class Doc
{
    /// <summary>The version of the vocabulary this library writes, and the highest it reads.</summary>
    public const int Version = 1;
    public const string Prefix = "LABDOMAIN1:";
    /// <summary>The kind of a job that asks for a label for each item.</summary>
    public const string Labels = "labels";
    /// <summary>The largest document that is read, in bytes.</summary>
    public const int MaxDoc = 256 * 1024;

    /// <summary>
    /// What a program calls a message carrying one of these documents, when it sends it over a link that names what
    /// it carries (lablink's <c>kind</c>, say). It is here, in the vocabulary all of them already share, because it
    /// is the name of <i>this</i> thing: a labdomain document. A sender and a receiver that both use labdomain
    /// therefore agree on it without agreeing anything with each other, and nothing in labdomain knows or needs the
    /// link it travels over.
    /// </summary>
    public const string LinkKind = "labdomain.document";

    /// <summary>
    /// The one field that carries the document, as <see cref="Code"/>. A link's field values may be scalars only,
    /// and a document is not one, so what travels is its compact code.
    /// </summary>
    public const string LinkField = "document";

    [JsonPropertyName("lab")] public int Lab { get; set; } = Version;
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    [JsonPropertyName("from")] public string? From { get; set; }
    [JsonPropertyName("job")] public string? Job { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    /// <summary>This part and how many there are; null: all there is.</summary>
    [JsonPropertyName("part")] public int[]? Part { get; set; }
    [JsonPropertyName("items")] public List<Item> Items { get; set; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // µ and ° as they are: this is never put in a web page
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>A document from its JSON. Throws <see cref="LabDomainException"/> if it isn't one this version reads.</summary>
    public static Doc FromJson(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject o || o["lab"] is not JsonValue v || !v.TryGetValue<int>(out var version))
                throw new LabDomainException("The code holds something else.");
            if (version > Version) throw new LabDomainException("The code was made by a newer program: update this one.");
            return o.Deserialize<Doc>(Options) ?? throw new LabDomainException("The code holds something else.");
        }
        catch (JsonException e) { throw new LabDomainException("The code holds something this program can't read: " + e.Message); }
    }

    /// <summary>Whether a scanned text is a labdomain code (it may still be damaged).</summary>
    public static bool IsCode(string? text) => text?.TrimStart().StartsWith(Prefix, StringComparison.Ordinal) == true;

    /// <summary>This document as the text of one QR code.</summary>
    public string Code()
    {
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.SmallestSize, leaveOpen: true)) z.Write(Encoding.UTF8.GetBytes(ToJson()));
        return $"{Prefix}{Base45.Encode(packed.ToArray())}:";
    }

    /// <summary>Reads a scanned text. Throws <see cref="LabDomainException"/> with what is wrong.</summary>
    public static Doc Read(string text)
    {
        text = text.Trim();
        if (!text.StartsWith(Prefix, StringComparison.Ordinal)) throw new LabDomainException("This is not a labdomain code.");
        text = text[Prefix.Length..];
        if (!text.EndsWith(':')) throw new LabDomainException("The code is cut off: scan it again.");
        var packed = Base45.Decode(text[..^1]) ?? throw new LabDomainException("The code is damaged: scan it again.");
        byte[] json;
        try
        {
            using var z = new ZLibStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var plain = new MemoryStream();
            var buffer = new byte[8192];
            for (int n; (n = z.Read(buffer)) > 0;)
            {
                if (plain.Length + n > MaxDoc) throw new LabDomainException("The code holds too much.");
                plain.Write(buffer, 0, n);
            }
            json = plain.ToArray();
        }
        catch (InvalidDataException) { throw new LabDomainException("The code is damaged: scan it again."); }
        // .NET's reader stops quietly where the data does: the checksum at the end is compared here.
        if (packed.Length < 6 || Adler32(json) != (uint)(packed[^4] << 24 | packed[^3] << 16 | packed[^2] << 8 | packed[^1]))
            throw new LabDomainException("The code is damaged: scan it again.");
        return FromJson(Encoding.UTF8.GetString(json));
    }

    private static uint Adler32(byte[] data)
    {
        uint a = 1, b = 0;
        foreach (var x in data) { a = (a + x) % 65521; b = (b + a) % 65521; }
        return b << 16 | a;
    }
}

/// <summary>A slide, coverslip, tube or block.</summary>
public sealed class Item
{
    /// <summary>slide, coverslip, tube or block.</summary>
    [JsonPropertyName("what")] public string? What { get; set; }
    /// <summary>What is written on it, e.g. SL-0004.</summary>
    [JsonPropertyName("code")] public string? Code { get; set; }
    /// <summary>Its name in the program it is from, e.g. RNA lysate.</summary>
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("label")] public string? Label { get; set; }
    /// <summary>What it is of, by condition: cell_line → H9.</summary>
    [JsonPropertyName("of")] public Dictionary<string, string>? Of { get; set; }
    [JsonPropertyName("age_days")] public int? AgeDays { get; set; }
    [JsonPropertyName("collected")] public string? Collected { get; set; }
    [JsonPropertyName("fixed")] public string? Fixed { get; set; }
    [JsonPropertyName("made")] public string? Made { get; set; }
    /// <summary>What it was made from, by code.</summary>
    [JsonPropertyName("made_from")] public List<Source>? MadeFrom { get; set; }
    [JsonPropertyName("count")] public int? Count { get; set; }
    [JsonPropertyName("exposures")] public List<Exposure>? Exposures { get; set; }
    [JsonPropertyName("stains")] public List<Exposure>? Stains { get; set; }
    [JsonPropertyName("place")] public Place? Place { get; set; }
    [JsonPropertyName("details")] public Dictionary<string, string>? Details { get; set; }

    /// <summary>The day of a "when" (2026-12-24 or 2026-12-24T14:30), or null.</summary>
    public static DateTime? Day(string? when) =>
        when is { Length: >= 10 } && DateTime.TryParseExact(when[..10], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var d) ? d : null;
}

/// <summary>
/// One of the things an item was made from.
/// <para>
/// It names a code, not an id: a code is what is written on the tube and what a scan resolves, and
/// it is the only name two programs share. Well picks one well of a plate that carries one code.
/// </para>
/// </summary>
public sealed class Source
{
    /// <summary>The code written on it, e.g. P-0001.</summary>
    [JsonPropertyName("code")] public string? Code { get; set; }
    /// <summary>Which well of it, where the code is a plate's, e.g. A5.</summary>
    [JsonPropertyName("well")] public string? Well { get; set; }
    /// <summary>How many were taken, where they are counted.</summary>
    [JsonPropertyName("taken")] public int? Taken { get; set; }

    /// <summary>What to print: the code, and the well where there is one.</summary>
    public string Named() => string.IsNullOrEmpty(Well) ? Code ?? "" : $"{Code} {Well}";
}

/// <summary>A condition something was under, or a stain. The record is as LabelForge stores that condition's values.</summary>
public sealed class Exposure
{
    [JsonPropertyName("condition")] public string Condition { get; set; } = "";
    [JsonPropertyName("record")] public JsonObject? Record { get; set; }
    [JsonPropertyName("text")] public string? Text { get; set; }
    [JsonPropertyName("from")] public string? From { get; set; }
    [JsonPropertyName("until")] public string? Until { get; set; }
}

/// <summary>A storage unit, a box in it, a position in the box.</summary>
public sealed class Place
{
    [JsonPropertyName("unit")] public string? Unit { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    /// <summary>In °C.</summary>
    [JsonPropertyName("temperature")] public double? Temperature { get; set; }
    [JsonPropertyName("box")] public string? Box { get; set; }
    [JsonPropertyName("position")] public string? Position { get; set; }
}

/// <summary>Puts the parts of a job together as they are scanned, in any order.</summary>
public sealed class Parts
{
    private string? _job;
    private int _of;
    private readonly SortedDictionary<int, Doc> _parts = new();

    public int Have => _parts.Count;
    public int Of => _of;

    /// <summary>Adds a scanned document. The whole job once every part is there, else null (see <see cref="Have"/> and
    /// <see cref="Of"/>). A part of another job starts over with that one.</summary>
    public Doc? Add(Doc doc)
    {
        if (doc.Part is not [var n, var of] || of < 1) { Clear(); return doc; }
        if (doc.Job != _job || of != _of) { Clear(); (_job, _of) = (doc.Job, of); }
        if (n >= 1 && n <= of) _parts[n] = doc;
        if (_parts.Count < of) return null;
        var first = _parts.Values.First();
        var whole = new Doc
        {
            Lab = first.Lab, Kind = first.Kind, From = first.From, Job = first.Job, Name = first.Name,
            Items = _parts.Values.SelectMany(p => p.Items).ToList(),
        };
        Clear();
        return whole;
    }

    public void Clear() { _job = null; _of = 0; _parts.Clear(); }
}

/// <summary>Base 45 (RFC 9285): bytes in the characters of a QR code's alphanumeric mode.</summary>
internal static class Base45
{
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    public static string Encode(byte[] bytes)
    {
        var sb = new StringBuilder(bytes.Length * 3 / 2 + 2);
        for (var i = 0; i < bytes.Length; i += 2)
        {
            var pair = i + 1 < bytes.Length;
            var n = pair ? bytes[i] * 256 + bytes[i + 1] : bytes[i];
            for (var k = 0; k < (pair ? 3 : 2); k++) { sb.Append(Alphabet[n % 45]); n /= 45; }
        }
        return sb.ToString();
    }

    public static byte[]? Decode(string text)
    {
        var bytes = new List<byte>(text.Length * 2 / 3 + 1);
        for (var i = 0; i < text.Length; i += 3)
        {
            var len = Math.Min(3, text.Length - i);
            var n = 0;
            for (var k = len - 1; k >= 0; k--)
            {
                var d = Alphabet.IndexOf(text[i + k]);
                if (d < 0) return null;
                n = n * 45 + d;
            }
            if (len == 3 && n < 65536) { bytes.Add((byte)(n / 256)); bytes.Add((byte)n); }
            else if (len == 2 && n < 256) bytes.Add((byte)n);
            else return null;
        }
        return bytes.ToArray();
    }
}
