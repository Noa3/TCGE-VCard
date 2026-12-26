// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The pass the client may send for the player in an empty priority window of a combat step: the one question the match
/// screen and the continue path ask. The game whose rules have such windows answers it; every other game keeps each
/// window for the player.
/// </summary>
public static class CombatAutoPass
{
    /// <summary>The turn guide's caption key of a step whose empty windows may be passed, or null.</summary>
    public static string? StepKey(string? phaseStep) =>
        null;

    /// <summary>The received pass to send for the player, or null when the moment is theirs to decide.</summary>
    public static LegalAction? Pass(PlayerView view, string? gameId, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(view);
        return null;
    }
}
