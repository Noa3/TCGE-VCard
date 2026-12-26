// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Only values actually drawn on a face; fresh network collections are compared by value.</summary>
public static class CardAppearance
{
    public static bool Same(CardView? a, CardView? b) => ReferenceEquals(a, b) ||
        a is not null && b is not null && a.Id == b.Id && a.Name == b.Name && a.OracleText == b.OracleText &&
        a.IsToken == b.IsToken && a.SetCode == b.SetCode && a.CollectorNumber == b.CollectorNumber && a.Finish == b.Finish &&
        a.PrintedManaCost == b.PrintedManaCost &&
        a.Power == b.Power && a.Toughness == b.Toughness && a.Damage == b.Damage &&
        a.AttackingPlayer == b.AttackingPlayer && a.Types.SequenceEqual(b.Types) &&
        a.Keywords.SequenceEqual(b.Keywords) && a.Counters.SequenceEqual(b.Counters) &&
        a.BlockedBy.SequenceEqual(b.BlockedBy) && a.Farben.SequenceEqual(b.Farben);
}
