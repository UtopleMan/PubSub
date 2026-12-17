using System.Text.Json;
using System.Text.Json.Serialization;

namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class UndeserializableTextException() : Exception($"\"{UndeserializableText.Value}\" can't be deserialized.");

public sealed class UndeserializableText : JsonConverter<string>
{
    public const string Value = "undeserializable";

    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString()!;
        return text == Value ? throw new UndeserializableTextException() : text;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
