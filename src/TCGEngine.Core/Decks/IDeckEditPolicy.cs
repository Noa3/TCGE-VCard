// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// A game's own deck rules beyond <see cref="DeckBuildRules"/>, for the deck editor (<see cref="DeckBuilder"/>).
/// An <see cref="IDeckSource"/> implements it when its game has such rules; a source without it gets the
/// plain editor: cards found by id, no finishes, no card exempt from a copy limit, no designated cards.
/// </summary>
public interface IDeckEditPolicy
{
    /// <summary>Whether cards are found and counted by printing id and the source's own lookup.</summary>
    bool FindsByPrintingId { get; }

    /// <summary>Whether any number of copies of this card may be in a deck.</summary>
    bool IsExemptFromCopyLimits(CardDefinition card);

    /// <summary>Whether the card's own text sets how many of it a deck may hold.</summary>
    bool HasPrintedCopyLimit(CardDefinition card);

    /// <summary>A problem with the deck's designated cards (leader, signature spell), or null.</summary>
    DeckValidationIssue? DeckIssue(IReadOnlyDictionary<string, int> cards, string? leaderId, string? signatureSpellId);

    /// <summary>The format's legality answer for this many copies of a card, or null when it is allowed.</summary>
    DeckValidationIssue? LegalityIssue(string cardName, int copies);

    /// <summary>Whether the format designates a signature spell.</summary>
    bool SupportsSignatureSpell { get; }

    /// <summary>Why this card cannot be the signature spell, or null when it can.</summary>
    string? SignatureSpellRefusal(CardDefinition card);

    /// <summary>Whether the format lets a second card stand beside the leader (the module decides who may pair).</summary>
    bool SupportsSecondLeader => false;

    /// <summary>Why this card cannot stand beside that leader, or null when the two may pair.</summary>
    string? SecondLeaderRefusal(CardDefinition leader, CardDefinition card) => $"{card.Name} cannot stand beside {leader.Name}.";

    /// <summary>A problem with the deck's designated cards, a second leader included, or null.</summary>
    DeckValidationIssue? DeckIssue(IReadOnlyDictionary<string, int> cards, string? leaderId, string? signatureSpellId, string? secondLeaderId) =>
        DeckIssue(cards, leaderId, signatureSpellId);

    /// <summary>The finish a copy of this printing really has when <paramref name="finish"/> is asked for.</summary>
    string ResolveFinish(CardDefinition card, string finish);

    /// <summary>The finishes this printing was made in, the ordinary copy first.</summary>
    IReadOnlyList<string> OfferedFinishes(CardDefinition card);

    /// <summary>Which finish requests of a deck file are kept for this printing, and which lines are not.</summary>
    (IReadOnlyList<(string Finish, int Count)> Kept, IReadOnlyList<int> NotKept) SplitFinishes(
        CardDefinition card, IReadOnlyList<(string Finish, int Count)> requests, int copies);
}
