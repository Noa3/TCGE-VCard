// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>
/// Checks a deck list against a <see cref="VCardFormat"/>, one rule at a time, and names the rule it
/// broke.
/// </summary>
/// <remarks>
/// <para>
/// <b>A validator before a card pool.</b> The pool will build two decks, and a pool that builds an
/// illegal deck produces a match that cannot be played rather than a message at the lobby. So the
/// rules live here first, are tested against one deliberately broken deck per rule, and the pool is
/// then checked against the same code instead of against a reviewer's eye.
/// </para>
/// <para>
/// <b>The message names the paragraph.</b> "Deck is illegal" tells a player nothing and forces
/// whoever reads the bug report to re-derive the rule. Each refusal names rule 5.1.0.1, 5.1.0.2,
/// 5.1.1.1, 5.1.1.3 or 5.1.1.4, so the answer is in the sentence.
/// </para>
/// <para>
/// <b>Neutral cards are the one exemption, and it is stated rather than implied.</b> Rule 5.1.1.2
/// says Neutral cards do not count towards the elemental limit, which is why the element count
/// filters them out by name (<see cref="CountedElements"/>) instead of relying on them rarely appearing.
/// </para>
/// </remarks>
public static class VCardDeckValidator
{
    /// <summary>
    /// Returns null when the deck is legal for the format, otherwise a sentence naming the rule.
    /// </summary>
    /// <param name="format">The format the deck must satisfy.</param>
    /// <param name="deck">The cards, one entry per copy - a 50-card deck is fifty entries.</param>
    public static string? Validate(VCardFormat format, IReadOnlyList<VCardCard> deck)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(deck);

        // 5.1.0.1 "A Player's deck must consist of exactly 50 cards."
        if (deck.Count != format.DeckSize)
        {
            return $"The deck holds {deck.Count} cards, but rule 5.1.0.1 requires exactly " +
                   $"{format.DeckSize}.";
        }

        // A card nobody may play is not a deck-building rule but a data promise: a playable card
        // has at least one playable printing, and a deck built from collector-only printings would
        // be unplayable at the table.
        var unplayable = deck.FirstOrDefault(c => !c.Playable);
        if (unplayable is not null)
            return $"'{unplayable.Name}' has no playable printing, so it cannot be in a deck.";

        // 5.1.0.2 "A Deck must contain at least one Power Level 8 VTuber."
        if (deck.Count(c => c.Kind == VCardCardKind.Vt && c.PowerLevel == 8) < format.MinimumPowerLevel8Count)
        {
            return $"The deck contains no Power Level 8 VTuber, but rule 5.1.0.2 requires " +
                   $"at least {format.MinimumPowerLevel8Count}.";
        }

        // 5.1.1.1 "up to 2 unique Elements; this includes Mascots, VT's, and Worlds."
        // 5.1.1.2 "Neutral cards do not count towards the Elemental limit."
        var elements = CountedElements(deck);
        if (elements.Count > format.MaxElementsPerDeck)
        {
            return $"The deck uses {elements.Count} Elements ({string.Join(", ", elements)}), but " +
                   $"rule 5.1.1.1 allows at most {format.MaxElementsPerDeck}.";
        }

        // 5.1.1.3 three copies of each VT, Support or World; 5.1.1.4 two copies of each Mascot.
        foreach (var group in deck.GroupBy(c => c.Id, StringComparer.Ordinal))
        {
            var kind = group.First().Kind;
            var allowed = format.MaxCopiesFor(kind);
            if (group.Count() > allowed)
            {
                var rule = kind == VCardCardKind.Mascot ? "5.1.1.4" : "5.1.1.3";
                return $"'{group.First().Name}' appears {group.Count()} times, but rule {rule} allows " +
                       $"{allowed} copies of a {kind}.";
            }
        }

        return null;
    }

    /// <summary>
    /// The Elements a deck spends of the limit of 5.1.1.1, in deck order: every card's Element except none (a
    /// Support carries no Element) and Neutral, which 5.1.1.2 exempts.
    /// </summary>
    /// <remarks>
    /// <b>Neutral is a printed value, not a missing one.</b> Nine Worlds print <c>Neutral</c> in the Element field, so
    /// filtering empty values alone counted Neutral as a third Element and refused a Water deck with one Fire VTuber
    /// and a Neutral World. Public so an editor lists exactly the Elements a refusal
    /// talks about (<see cref="VCardDeckCheck"/>).
    /// </remarks>
    public static IReadOnlyList<string> CountedElements(IEnumerable<VCardCard> deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return deck
            .Select(c => c.Element)
            .Where(e => !string.IsNullOrWhiteSpace(e) && !string.Equals(e, NeutralElement, StringComparison.OrdinalIgnoreCase))
            .Select(e => e!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>The printed Element of the cards 5.1.1.2 exempts from the Elemental limit.</summary>
    public const string NeutralElement = "Neutral";

    /// <summary>True when <see cref="Validate"/> returns null.</summary>
    public static bool IsLegal(VCardFormat format, IReadOnlyList<VCardCard> deck) =>
        Validate(format, deck) is null;
}
