// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

public sealed partial class MatchRoom
{
    // Only the observation-only callback is contained here, never view building or engine execution.
    // Legacy full-state callbacks can mutate authoritative state; their failures must still escape.
    private bool TryObservedBotPolicy<T>(PlayerView view, Func<PlayerView, T?> choose,
        string stage, out T? choice) where T : class
    {
        try
        {
            choice = choose(view);
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            choice = null;
            // Exception messages/inner exceptions may contain private options, card identities or credentials.
            Console.Error.WriteLine($"[lobby {LobbyId}] bot seat {view.Viewer} {stage} policy failed: {error.GetType().Name}");
            return false;
        }
    }
}
