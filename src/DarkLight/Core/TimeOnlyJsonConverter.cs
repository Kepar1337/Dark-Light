using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkLight.Core;

/// <summary>
/// Serializes <see cref="TimeOnly"/> as <c>"HH:mm"</c> with the invariant culture (SPEC §6), so the
/// settings file does not change shape when the user switches Windows locale.
/// </summary>
public sealed class TimeOnlyJsonConverter : JsonConverter<TimeOnly>
{
    private const string Format = "HH:mm";

    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        string? text = reader.GetString();

        if (TimeOnly.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly value))
        {
            return value;
        }

        throw new JsonException($"Expected a time in the '{Format}' format but found '{text}'.");
    }

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
}
