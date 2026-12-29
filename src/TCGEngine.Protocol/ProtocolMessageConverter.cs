// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TCGEngine.Server;

/// <summary>
/// Polymorphic serialization for the protocol's two open unions.
///
/// A client in another language gets a <c>type</c> field it can switch on; a .NET client gets the
/// right record back. The discriminator is <c>type</c> on read and <c>$type</c> on write, matching
/// the replay format: the engine's own action converter already uses <c>$type</c>, and having two
/// conventions in one codebase is how a client ends up sending the wrong field name.
///
/// An unknown type is a rejection, never an exception. A server that crashes because a client
/// mentioned a message it has not heard of is a server one bad build can take down.
/// </summary>
public sealed class ProtocolMessageConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeof(ClientMessage).IsAssignableFrom(typeToConvert)
        || typeof(ServerMessage).IsAssignableFrom(typeToConvert);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(
            typeof(Inner<>).MakeGenericType(typeToConvert))!;

    private sealed class Inner<T> : JsonConverter<T> where T : class
    {
        public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
                throw new JsonException("A message must be a JSON object.");

            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;

            if (!root.TryGetProperty("$type", out var tag)
                && !root.TryGetProperty("type", out tag))
            {
                return null;
            }

            var name = tag.GetString();
            if (name is null)
                return null;

            // The union is whichever base the caller asked for, so a server message is not looked up
            // among the client types and vice versa.
            var target = Resolve(name, typeToConvert);
            if (target is null)
                return null;

            var result = JsonSerializer.Deserialize(root.GetRawText(), target, WithoutSelf());
            return result as T;
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            // The payload is written as a nested object and the discriminator alongside it, so the
            // result is one JSON document. Serializing the payload first and appending the tag
            // afterwards produces two documents with nothing joining them, which is not JSON.
            writer.WriteStartObject();

            // The runtime writes the payload's own properties into the current object. Doing it this
            // way keeps a record's "Type" property - which would collide with the wire name - from
            // ever being emitted.
            var payload = JsonSerializer.SerializeToElement(value, value.GetType(), WithoutSelf());

            foreach (var property in payload.EnumerateObject())
            {
                if (property.NameEquals("$type") || property.NameEquals("type")
                    || ((value is HelloMessage or WelcomeMessage) && property.NameEquals("protocol")))
                    continue;

                if ((value is SetCardBackMessage && property.NameEquals("rgb"))
                    || (value is CardBacksMessage && property.NameEquals("backs")))
                {
                    // The byte-array writer already emits valid compact base64. JsonElement.WriteTo
                    // escapes '+' again, inflating canonical pixels beyond the fixed socket budget.
                    // Preserve only these serializer-produced JSON values, not untrusted raw text.
                    writer.WritePropertyName(property.Name);
                    writer.WriteRawValue(property.Value.GetRawText());
                }
                else property.WriteTo(writer);
            }

            // Whoever says hello or welcome speaks this build's version; a caller cannot forget it.
            if (value is HelloMessage or WelcomeMessage) writer.WriteNumber("protocol", WireTransport.Version);
            writer.WriteString("$type", DiscriminatorFor(value));
            writer.WriteEndObject();
        }

        private static JsonSerializerOptions WithoutSelf() => WireProtocol.ForNested;
    }

    /// <summary>
    /// Maps a wire name to a record type.
    ///
    /// Matching is by the record's own name, case-insensitively, so <c>createLobby</c> and
    /// <c>CreateLobby</c> both work and a client is not forced to guess the exact casing.
    /// </summary>
    public static Type? Resolve(string name, Type union)
    {
        // GetTypes() returns the declared types, and every message is declared in this assembly, so
        // the whole set is one flat scan. A base type that is itself abstract is skipped so a client
        // cannot send "ClientMessage" and get something back.
        foreach (var type in union.Assembly.GetTypes())
        {
            if (!union.IsAssignableFrom(type) || type.IsAbstract)
                continue;

            if (string.Equals(type.Name, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(DiscriminatorFor(type), name, StringComparison.OrdinalIgnoreCase))
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>
    /// The wire name for a message: its record name, with no suffix.
    ///
    /// Accepts a type as well as an instance because <see cref="Resolve"/> needs to ask the question
    /// before it has an object. One method rather than two, so the two answers cannot disagree.
    /// </summary>
    internal static string DiscriminatorFor(object messageOrType)
    {
        var type = messageOrType as Type ?? messageOrType.GetType();
        var name = type.Name;

        return name.EndsWith("Message", StringComparison.Ordinal)
            ? name[..^"Message".Length]
            : name;
    }
}
