// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

/// <summary>
/// A deck the server offers, and what it is good for.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the list says "legal for what" and not just "legal".</b> A deck is not legal or illegal
/// on its own; it is legal for a format. The 60-card starter decks are exactly legal in Constructed
/// and exactly wrong for formats of another size, and a list that only said "legal" would
/// leave the client to guess - which is how a player builds a Limited deck out of a Constructed one
/// and is refused at the table with a message they could have had before they started.
/// </para>
/// <para>
/// The check is the server's own format rules of the game, run over the deck as it
/// will actually be dealt, so the answer cannot drift from the rule that will enforce it.
/// </para>
/// </remarks>
public sealed record DeckInfoView
{
    public required string DeckId { get; init; }

    public required int CardCount { get; init; }

    public required int DistinctCards { get; init; }

    /// <summary>Format name to the reason it is refused, or null when the deck is legal there.</summary>
    public required IReadOnlyDictionary<string, string?> LegalIn { get; init; }

    /// <summary>The formats this deck can actually be played in, by name.</summary>
    public IReadOnlyList<string> PlayableFormats =>
        LegalIn.Where(kv => kv.Value is null).Select(kv => kv.Key).ToList();

    /// <summary>
    /// The distinct cards this deck uses, with the counts.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>And why they are here even though a menu does not need them.</b> A client that wants
    /// to download a deck's illustrations needs to know which cards the deck is. Without this the
    /// client has a deck id, a card count and a legality answer, and nothing that identifies a
    /// single card - so the image dialog, the store, the provider and the downloader were all
    /// written and none of them could be reached from the game.
    /// </para>
    /// <para>
    /// <b>Distinct, with counts, because a download plan counts anyway.</b> A forty-card deck
    /// holds about fifteen distinct cards; sending forty rows to plan fifteen downloads is a
    /// message that grows with deck size for no gain, and the count is what the dialog shows next
    /// to a card name anyway.
    /// </para>
    /// <para>
    /// <b>Set code and collector number travel with the name.</b> A card name does not identify a
    /// printing - a great many cards exist in more than one set. The
    /// provider addresses printings by set and number, so a list carrying names alone would ask
    /// for whichever printing it happened to find, which is how a deck ends up illustrated with
    /// the wrong art.
    /// </para>
    /// </remarks>
    public IReadOnlyList<DeckCardView> Cards { get; init; } = [];
}

/// <summary>
/// One distinct card in a deck, with the printing it was asked for.
/// </summary>
/// <param name="Name">The printed card name.</param>
/// <param name="SetCode">The set the printing is from, e.g. "Darksteel".</param>
/// <param name="CollectorNumber">The number within that set.</param>
/// <param name="Count">How many the deck holds.</param>
/// <remarks>
/// A mirror of the server's own view rather than a guess the client makes: the client has no card
/// pool and could not produce these rows even if it wanted to.
/// </remarks>
public sealed record DeckCardView(
    string Name,
    string SetCode,
    string CollectorNumber,
    int Count);
