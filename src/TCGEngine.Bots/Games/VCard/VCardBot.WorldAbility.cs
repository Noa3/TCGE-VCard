// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Bots;

public sealed partial class VCardBot
{
    /// <summary>
    /// [v1] Whether to use the Active World's ability ("Players may use this ability once on their turn"), judged from the offer's
    /// label, which carries the World's printed text: used when it can only help this seat ("Look at the top card of your deck, you
    /// may put it back on the top or bottom"); not when one outcome discards cards from this seat's own deck (a coin that mills either
    /// deck is even, and an empty deck costs every own VTuber a Power Level for good, 8.2.10.1). The rules allow one use a turn, so
    /// the bot cannot loop on it.
    /// </summary>
    private static int WorldAbilityScore(IReadOnlyList<LegalAction> offers, GameAction action)
    {
        var label = offers.FirstOrDefault(offer => ReferenceEquals(offer.Action, action))?.Label ?? string.Empty;
        if (label.Contains("discard the top card of your deck", StringComparison.OrdinalIgnoreCase))
            return 0;
        return PassScore + 3;
    }
}
