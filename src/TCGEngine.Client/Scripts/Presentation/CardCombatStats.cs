// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Labels the current authorized combat values, never stats printed in cached artwork.</summary>
public static class CardCombatStats
{
    public static string? Text(CardView? card)
    {
        if (card is null) return null;
        if (card.Types.Contains("Monster", StringComparer.OrdinalIgnoreCase))
            return FormattableString.Invariant($"ATK {card.Power} · DEF {card.Toughness}");
        if (VCardPowerLevel(card) is { } level)
            return level.Fighting == level.Own
                ? FormattableString.Invariant($"PL {level.Fighting}")
                : FormattableString.Invariant($"PL {level.Fighting} ({level.Own})");
        return card.Types.Contains("Creature", StringComparer.OrdinalIgnoreCase)
            ? FormattableString.Invariant($"{card.Power} / {card.Toughness}") : null;
    }

    /// <summary>
    /// A VTuber's Power Level as the VCard module projects it: Power is the level it fights with now,
    /// Toughness its own. Null for anything that is not a VTuber, or for a view that carries no level
    /// (a sender older than the projection sends 0/0, and a PL of 0 for both is no VTuber anyone printed).
    /// </summary>
    public static (int Fighting, int Own)? VCardPowerLevel(CardView card) =>
        card.Types.Contains("Vt", StringComparer.Ordinal) && (card.Power > 0 || card.Toughness > 0)
            ? (card.Power, card.Toughness) : null;
}
