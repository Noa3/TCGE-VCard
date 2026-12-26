// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Core;

/// <summary>
/// The cards a game deals: the deck list for a seat, and the definitions behind the ids.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists.</b> The lobby asked one game's card pool type for its deck ids and for the
/// cards behind them, in six places across two files. That is the same assumption as the format
/// lookup, one layer down: the only place that could deal cards was written in one game's type.
/// A lobby of any other game could not be dealt at all, and the failure would have been a missing
/// method rather than a refused game.
/// </para>
/// <para>
/// <b>Deliberately two members.</b> The lobby needs to list what a game offers and to read one
/// deck; it does not need to know how a deck is built, when a card may be played, or what a
/// Level is. A wider interface here would put game rules into a type the server uses to deal
/// cards, which is the coupling this file exists to remove - not to move somewhere else.
/// </para>
/// <para>
/// <b>Implementations exist per game</b> and are reached through <see cref="SpielRegistry"/>, so
/// a lobby asks its game for its cards and never names a pool.
/// </para>
/// </remarks>
public interface ICardPool
{
    /// <summary>The decks this pool offers, by id.</summary>
    IReadOnlyCollection<string> DeckIds { get; }

    /// <summary>
    /// The card ids in one deck.
    /// </summary>
    /// <remarks>
    /// Throws for an unknown deck rather than returning an empty list. An empty deck is a game
    /// that starts with nobody holding a card and no rule broken; an exception at the lobby is a
    /// message naming the deck, which is the difference between a bug report and a mystery.
    /// </remarks>
    IReadOnlyList<string> GetDeckById(string deckId);

    /// <summary>
    /// The definitions behind the ids, for a match's card registry.
    /// </summary>
    /// <remarks>
    /// Called once per match, at setup, and the result is every card any seat may be dealt. A pool
    /// that does not carry its definitions would deal ids the rules cannot look up, and the
    /// failure would surface in the first turn as an unreadable card rather than at the lobby.
    /// </remarks>
    IReadOnlyCollection<CardDefinition> Definitions { get; }
}

/// <summary>
/// A pool built from a plain dictionary, for a game whose cards are code rather than a file.
/// </summary>
/// <remarks>
/// The starter sets of both modules are this: a few dozen cards in source. A pool that reads a
/// catalogue is a different class with the same two members plus whatever the file needs - a
/// loader, a format guesser, a report - because the lobby only ever asks for the same two things
/// from either.
/// </remarks>
public sealed class SimpleCardPool : ICardPool
{
    private readonly Dictionary<string, IReadOnlyList<string>> _decks;
    private readonly Dictionary<string, CardDefinition> _definitionen;

    /// <param name="decks">The decks offered, by id.</param>
    /// <param name="definitionen">
    /// The definitions the decks refer to. Missing ones are not an error here: a deck may name a
    /// card the pool does not carry, and the game rules refuse to summon a monster whose Level
    /// cannot be read. Refusing it at registration instead would make a partially loaded catalogue
    /// unusable, which is the opposite of what a catalogue import is for.
    /// </param>
    public SimpleCardPool(
        IReadOnlyDictionary<string, IReadOnlyList<string>> decks,
        IReadOnlyCollection<CardDefinition> definitionen)
    {
        ArgumentNullException.ThrowIfNull(decks);
        ArgumentNullException.ThrowIfNull(definitionen);

        _decks = new Dictionary<string, IReadOnlyList<string>>(decks, StringComparer.Ordinal);
        // ToArray(), nicht ToDictionary(): der Konstruktor nimmt eine Aufzaehlung, und ein
        // IReadOnlyDictionary.Values ist zwar eine, aber Materialisieren ist hier zugleich billiger
        // und eindeutiger als die Typumwandlung, die ein Dictionary zurueckgeben wuerde.
        _definitionen = definitionen.ToArray().ToDictionary(d => d.Id, d => d, StringComparer.Ordinal);
    }

    public IReadOnlyCollection<string> DeckIds => _decks.Keys;

    public IReadOnlyCollection<CardDefinition> Definitions => _definitionen.Values;

    public IReadOnlyList<string> GetDeckById(string deckId) =>
        _decks.TryGetValue(deckId, out var deck)
            ? deck
            : throw new KeyNotFoundException(
                $"Unknown deck '{deckId}'. This pool offers: {string.Join(", ", _decks.Keys)}.");
}
