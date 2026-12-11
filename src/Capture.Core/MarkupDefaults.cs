using System.Text.Json;
using System.Text.Json.Serialization;
namespace Capture.Core;

// Per-tool starting style for new annotations. Unset properties fall back to the built-in style.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MarkupStyle
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Stroke { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Fill { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? TextColor { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? StrokeWidth { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? FontSize { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? Shadow { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? BlurRadius { get; init; }
}

public static class MarkupDefaults
{
    public static readonly string[] Kinds = ["highlight", "rectangle", "ellipse", "line", "arrow", "text", "callout", "blur", "redact"];
    private static readonly JsonSerializerOptions Options = new(GuideJson.Options) { WriteIndented = false };

    public static Dictionary<string, MarkupStyle> Parse(JsonElement element)
    {
        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return [];
        if (element.ValueKind != JsonValueKind.Object || element.GetRawText().Length > 16 * 1024) throw new InvalidDataException("Invalid markup defaults.");
        Dictionary<string, MarkupStyle>? value;
        try { value = element.Deserialize<Dictionary<string, MarkupStyle>>(Options); }
        catch (JsonException) { throw new InvalidDataException("Invalid markup defaults."); }
        value ??= [];
        Validate(value);
        return value;
    }

    public static void Validate(IReadOnlyDictionary<string, MarkupStyle> value)
    {
        foreach (var (kind, s) in value)
        {
            if (!Kinds.Contains(kind) || s is null) throw new InvalidDataException("Unknown markup tool in defaults.");
            if ((s.Stroke is not null && !Color(s.Stroke)) || (s.TextColor is not null && !Color(s.TextColor)) || (s.Fill is not null && s.Fill != "transparent" && !Color(s.Fill)))
                throw new InvalidDataException("Markup default colours must be #rrggbb.");
            if (s.StrokeWidth is { } w && (!double.IsFinite(w) || w < 1 || w > 40)) throw new InvalidDataException("Default outline width must be 1–40.");
            if (s.FontSize is { } f && (!double.IsFinite(f) || f < 8 || f > 256)) throw new InvalidDataException("Default font size must be 8–256.");
            if (s.BlurRadius is { } b && (b < 2 || b > 64)) throw new InvalidDataException("Default blur strength must be 2–64.");
        }
    }

    private static bool Color(string value) => value.Length == 7 && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);
}
