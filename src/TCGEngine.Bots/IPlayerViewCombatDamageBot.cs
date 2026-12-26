// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Bots;

/// <summary>Opt-in combat-damage assignment policy receiving only the seat's authorized observation.</summary>
/// <remarks>Return an exact received assignment or null. Other legacy action policies remain full-state.</remarks>
public interface IPlayerViewCombatDamageBot
{
    GameAction? DecideCombatDamage(PlayerView view);
}
