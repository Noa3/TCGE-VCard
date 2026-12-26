// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Comparisons between two drafts of the deck editor.</summary>
public static class DeckDrafts
{
    /// <summary>
    /// Whether two drafts hold the same printings in the same numbers, and the same leader card.
    /// </summary>
    /// <remarks>
    /// Asked of the decks, not of their texts. The editor writes a printing a player picks, so equal texts are
    /// by now the same deck for every card the reader of deck files can name; this stays the check where it
    /// cannot, and wherever a draft is exchanged for what a text reads back as.
    /// </remarks>
    public static bool HoldTheSameCards(DeckBuilder one, DeckBuilder other)
    {
        ArgumentNullException.ThrowIfNull(one);
        ArgumentNullException.ThrowIfNull(other);
        return one.Leader?.Id == other.Leader?.Id && one.Cards.Count == other.Cards.Count
            && one.Cards.All(id => one.CountOf(id) == other.CountOf(id));
    }

    /// <summary>
    /// The names of the cards <paramref name="draft"/> holds that <paramref name="other"/> does not hold as the
    /// same printing in the same number: each name once, in the order of the names. It is what a player is told
    /// to look for when a draft cannot be carried over.
    /// </summary>
    public static IReadOnlyList<string> NamesHeldDifferently(DeckBuilder draft, DeckBuilder other)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(other);
        var cards = draft.CardNames();
        return draft.Cards.Where(id => draft.CountOf(id) != other.CountOf(id))
            .Select(id => cards.GetValueOrDefault(id)?.Name ?? id)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
