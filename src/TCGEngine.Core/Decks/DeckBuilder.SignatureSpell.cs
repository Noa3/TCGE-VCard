// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Core;

/// <summary>
/// The Signature Spell, a second card some formats designate in the deck's header: the deck workshop's API. Whether a
/// format has one, and which cards may be it, the deck policy answers.
/// </summary>
/// <remarks>
/// <para>
/// <b>Like the leader, a designation and a card.</b> <see cref="SetSignatureSpell"/> marks a card the policy accepts and
/// puts one copy of it into the deck - it counts among the deck's cards - and <see cref="ToDeckFile"/> writes it as a
/// <c>SIGNATURE:</c> line beside the leader's header line. Clearing the designation leaves the card in the deck, as
/// <see cref="ClearLeader"/> does.
/// </para>
/// <para>
/// <b>What is checked where.</b> Setting refuses only what can never be a Signature Spell here: a format without one, a
/// card the pool does not know, a card of a kind the policy refuses. Whether it fits the leader's colours
/// and is held exactly once is a property of the whole deck, reported by <see cref="ValidateIssues"/> with
/// <see cref="DeckValidationCode.SignatureSpell"/> or <see cref="DeckValidationCode.LeaderIdentity"/> - the same
/// answer the server's upload check and the match admission give.
/// </para>
/// </remarks>
public sealed partial class DeckBuilder
{
    /// <summary>The deck's Signature Spell, once one is designated; null in every other format.</summary>
    public CardDefinition? SignatureSpell { get; private set; }

    /// <summary>Whether this deck's format has a Signature Spell, so the workshop offers the action.</summary>
    public bool SupportsSignatureSpell => _policy?.SupportsSignatureSpell == true;

    /// <summary>Whether this card could be designated as the Signature Spell, by its kind alone.</summary>
    public bool CanBeSignatureSpell(CardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return SupportsSignatureSpell && _policy!.SignatureSpellRefusal(card) is null;
    }

    /// <summary>Removes the Signature Spell designation without removing the card from the deck.</summary>
    public void ClearSignatureSpell() => SignatureSpell = null;

    /// <summary>
    /// Designates the deck's Signature Spell by name or definition id and puts one copy of it into the deck; null on
    /// success, else the reason as one English sentence.
    /// </summary>
    public string? SetSignatureSpell(string cardName)
    {
        ArgumentNullException.ThrowIfNull(cardName);

        if (!SupportsSignatureSpell)
            return $"{_source.DisplayName} is played without a Signature Spell.";

        var definition = FindCard(cardName);
        if (definition is null)
            return $"'{cardName}' is not a card this game knows.";

        if (_policy!.SignatureSpellRefusal(definition) is { } refusal)
            return refusal;

        var proposedSize = _cards.Values.Sum(value => (long)value) - _cards.GetValueOrDefault(definition.Id) + 1;
        if (proposedSize > int.MaxValue)
            return "The card count exceeds the supported range.";

        SignatureSpell = definition;
        // One copy, inside the deck's size, exactly as SetLeader keeps the leader.
        _cards[definition.Id] = 1;
        FitMarks(definition);

        // A header that names a printing by its id keeps that printing, as the leader's does.
        if (cardName.Equals(definition.Id, StringComparison.OrdinalIgnoreCase)
            && _source.Find(definition.Name)?.Id != definition.Id)
            _printingSelections[definition.Id] = new DeckList.Entry(definition.Id, 1, null, null);

        return null;
    }
}
