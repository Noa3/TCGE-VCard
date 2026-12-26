// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// A second leader card beside the leader, for formats whose module allows one (<see cref="IDeckEditPolicy.SupportsSecondLeader"/>):
/// the deck workshop's API. Like the Signature Spell, a designation and a card: setting it puts one copy into the deck,
/// clearing it keeps the card. The module says why two cards may not pair (<see cref="IDeckEditPolicy.SecondLeaderRefusal"/>).
/// </summary>
public sealed partial class DeckBuilder
{
    /// <summary>The second leader card, once one is designated.</summary>
    public CardDefinition? SecondLeader { get; private set; }

    /// <summary>Whether this deck's format allows a second leader card, so the workshop offers the action.</summary>
    public bool SupportsSecondLeader => _policy?.SupportsSecondLeader == true;

    /// <summary>Why this card could not stand beside the current leader, or null when it could.</summary>
    public string? SecondLeaderRefusal(CardDefinition card)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (!SupportsSecondLeader) return $"{_source.DisplayName} is played with one leader card.";
        if (Leader is null) return "Choose the leader first.";
        if (Leader.Id == card.Id) return $"{card.Name} is already the leader.";
        return _policy!.SecondLeaderRefusal(Leader, card);
    }

    /// <summary>Removes the second leader designation without removing the card from the deck.</summary>
    public void ClearSecondLeader() => SecondLeader = null;

    /// <summary>Designates the second leader card by name or definition id; null on success, else the reason as one sentence.</summary>
    public string? SetSecondLeader(string cardName)
    {
        ArgumentNullException.ThrowIfNull(cardName);
        var definition = FindCard(cardName);
        if (definition is null) return $"'{cardName}' is not a card this game knows.";
        if (SecondLeaderRefusal(definition) is { } refusal) return refusal;
        SecondLeader = definition;
        _cards[definition.Id] = 1;
        FitMarks(definition);
        if (cardName.Equals(definition.Id, StringComparison.OrdinalIgnoreCase) && _source.Find(definition.Name)?.Id != definition.Id)
            _printingSelections[definition.Id] = new DeckList.Entry(definition.Id, 1, null, null);
        return null;
    }
}
