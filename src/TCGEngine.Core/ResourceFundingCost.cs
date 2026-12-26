// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Viewer-authorized resource planning data, never permission to cast, activate or pay.</summary>
public sealed record ResourceFundingCost(
    int AnyAmount,
    IReadOnlyDictionary<string, int> Specific,
    IReadOnlyList<string> SpendableTypes);

/// <summary>
/// What one activation of a viewer's own permanent costs, so a planner can save toward it.
/// </summary>
/// <remarks>
/// A card's own <see cref="ResourceFundingCost"/> is the price of casting it, which is the only
/// funding data a hand card can have. A permanent already on the battlefield spends mana on named
/// abilities instead, and an activated ability of a permanent in play is not reachable from the
/// casting cost at all - the two numbers are unrelated ({W} on the card, {1} on the equip). The
/// ability id travels with the cost because one permanent prints several abilities with different
/// prices, and a planner that guessed between them would tap for an activation nobody asked for.
/// Like every other projection field this is planning data, never permission to activate anything.
/// </remarks>
public sealed record ActivationFundingCost(string AbilityId, ResourceFundingCost Cost);
