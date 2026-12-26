// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text.Json;

namespace TCGEngine.Core;

/// <summary>Reads player-target intent without lossy defaults or alias masking.</summary>
internal static class PlayerTargetReader
{
    public static IReadOnlyList<PlayerId> Read(JsonElement root)
    {
        var fields = root.EnumerateObject()
            .Where(property => property.Name.Equals("PlayerTargets", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (fields.Length == 0) return Array.Empty<PlayerId>();
        if (fields.Any(field => field.Value.ValueKind != JsonValueKind.Array))
            throw new JsonException("Invalid player targets: expected an array.");
        // Historical repeated empty aliases carry no intent. Nonempty duplicates are ambiguous.
        if (fields.Length > 1 && fields.Any(field => field.Value.GetArrayLength() != 0))
            throw new JsonException("Invalid player targets: repeated target fields.");
        return ReadArray(fields[0].Value);
    }

    internal static IReadOnlyList<PlayerId> ReadArray(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
            throw new JsonException("Invalid player targets: expected an array.");
        return value.EnumerateArray().Select(ReadId).ToArray();
    }

    private static PlayerId ReadId(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var values = element.EnumerateObject()
                .Where(property => property.Name.Equals("Value", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (values.Length != 1) throw new JsonException("Invalid player targets: ambiguous player id.");
            element = values[0].Value;
        }
        int value;
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value) && value >= 0)
            return new PlayerId(value);
        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString()!;
            var digits = text.Length > 0 && text[0] is 'P' or 'p' ? text.AsSpan(1) : text.AsSpan();
            if (int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 0)
                return new PlayerId(value);
        }
        throw new JsonException("Invalid player targets: invalid player id.");
    }
}
