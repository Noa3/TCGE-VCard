// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json.Serialization;

namespace TCGEngine.Core;

/// <summary>Server-owned xoshiro256** continuation data; never part of a player's projection.</summary>
public sealed class RandomStreamState
{
    [JsonRequired] public string Label { get; init; } = "";
    [JsonRequired] public ulong S0 { get; init; }
    [JsonRequired] public ulong S1 { get; init; }
    [JsonRequired] public ulong S2 { get; init; }
    [JsonRequired] public ulong S3 { get; init; }

    internal static RandomStreamState? Capture(IRandomSource source)
    {
        if (source is not DeterministicRandom random) return null;
        var state = random.State;
        return new() { Label = random.Label, S0 = state.S0, S1 = state.S1, S2 = state.S2, S3 = state.S3 };
    }

    internal bool ValidFor(string label) => string.Equals(Label, label, StringComparison.Ordinal)
        && (S0 | S1 | S2 | S3) != 0;
}
