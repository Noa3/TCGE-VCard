// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

public sealed partial class VCardRules
{
    /// <summary>
    /// A question that offers hidden cards by name (a deck search, most of all) lets the player it asks read those cards.
    /// </summary>
    /// <remarks>
    /// <b>Nothing new is told.</b> Only the player who is asked, only while the question is open, and only a card whose option
    /// already carries its printed name: an option that hides what it stands for ("a card from the opponent's hand") opens nothing.
    /// The table then shows the printed cards to choose from instead of a list of names.
    /// </remarks>
    public bool CanInspectHiddenCard(MatchState state, PlayerId viewer, CardInstance card)
    {
        if (state.PendingDecisions.Count == 0) return false;
        foreach (var question in state.PendingDecisions)
        {
            if (question.Player != viewer) continue;
            foreach (var option in question.Options)
                if (option.Card == card.Id) return string.Equals(option.Label, state.Cards.GetDefinition(card.Id).Name, StringComparison.Ordinal);
        }
        return false;
    }
}
