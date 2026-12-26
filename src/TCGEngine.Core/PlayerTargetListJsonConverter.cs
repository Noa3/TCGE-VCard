// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TCGEngine.Core;

/// <summary>Uses the strict action player-id encodings for resolution snapshot lists too.</summary>
internal sealed class PlayerTargetListJsonConverter : JsonConverter<IReadOnlyList<PlayerId>>
{
    public PlayerTargetListJsonConverter() { }

    public override bool HandleNull => true;

    public override IReadOnlyList<PlayerId> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return PlayerTargetReader.ReadArray(document.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<PlayerId> value, JsonSerializerOptions options)
    {
        if (value is null) throw new JsonException("Invalid player targets: expected an array.");
        writer.WriteStartArray();
        foreach (var player in value) JsonSerializer.Serialize(writer, player, options);
        writer.WriteEndArray();
    }
}
