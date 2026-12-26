// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

public sealed partial class CoinTosser
{
    internal static RandomStreamState? CaptureRandomState(IEffectRuntime runtime) =>
        Streams.TryGetValue(runtime, out var map) && map.TryGetValue(Label, out var stream)
            ? RandomStreamState.Capture(stream) : null;

    internal static bool ValidRandomState(RandomStreamState state, string rootLabel) =>
        state.ValidFor(rootLabel + "/" + Label);

    internal static void RestoreRandomState(IEffectRuntime runtime, RandomStreamState? state)
    {
        // Tossers consult this runtime-owned map on each toss. Replace abandoned future state,
        // including a stream first created after the savepoint, without consuming the root again.
        Streams.Remove(runtime);
        if (state is null) return;
        var stream = new DeterministicRandom(1, state.Label);
        stream.RestoreState(state.S0, state.S1, state.S2, state.S3);
        Streams.Add(runtime, new Dictionary<string, IRandomSource>(StringComparer.Ordinal) { [Label] = stream });
    }
}
