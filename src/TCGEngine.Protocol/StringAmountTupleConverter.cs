// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TCGEngine.Server;

/// <summary>Explicit wire representation for pool/cost pairs; never enables arbitrary public fields.</summary>
public sealed class StringAmountTupleConverter : JsonConverter<(string Key, int Amount)>
{
    public override (string Key, int Amount) Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("Expected a string/amount pair object.");
        using var document = JsonDocument.ParseValue(ref reader);
        string? key = null;
        var amount = 0;
        var hasKey = false;
        var hasAmount = false;
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (property.Name.Equals("key", StringComparison.OrdinalIgnoreCase) || property.Name.Equals("item1", StringComparison.OrdinalIgnoreCase))
            {
                if (hasKey || property.Value.ValueKind != JsonValueKind.String) throw new JsonException("Invalid or repeated pair key.");
                hasKey = true;
                key = property.Value.GetString();
            }
            else if (property.Name.Equals("amount", StringComparison.OrdinalIgnoreCase) || property.Name.Equals("item2", StringComparison.OrdinalIgnoreCase))
            {
                if (hasAmount || !property.Value.TryGetInt32(out amount)) throw new JsonException("Invalid or repeated pair amount.");
                hasAmount = true;
            }
        }
        // Earlier wire options wrote tuples as empty objects; there is no value to recover.
        if (!hasKey && !hasAmount) return (string.Empty, 0);
        if (!hasKey || !hasAmount) throw new JsonException("Incomplete string/amount pair.");
        return (key!, amount);
    }

    public override void Write(Utf8JsonWriter writer, (string Key, int Amount) value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("key", value.Key ?? string.Empty);
        writer.WriteNumber("amount", value.Amount);
        writer.WriteEndObject();
    }
}
