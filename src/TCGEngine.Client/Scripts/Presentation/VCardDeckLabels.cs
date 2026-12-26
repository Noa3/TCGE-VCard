// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The catalogue key naming a built-in deck, by the deck id a room offers it under.
/// </summary>
/// <remarks>
/// The server offers built-in decks by id only (names come with uploaded decks), so a VCard room listed
/// "water-rising-tide" and "fire-ember-court". The VCard ids are the module's own constants; another game's
/// starter ids are named by its own lines; anything else keeps the name or id the room already shows. The two first
/// lists keep their names, so a seat or replay that still holds one is named, but no screen offers them
/// (<see cref="IsRetired"/>): the four starters show the whole game, the two first lists had nothing to evolve.
/// </remarks>
public static class VCardDeckLabels
{
    public static string? Key(string? deckId) => deckId switch
    {
        VCardStarterDecks.WaterId => "vcard.deck.water",
        VCardStarterDecks.FireId => "vcard.deck.fire",
        VCardStarterDecks.WaterTideId => "vcard.deck.tidecaller",
        VCardStarterDecks.FireWildfireId => "vcard.deck.wildfire",
        VCardStarterDecks.GrassOvergrowthId => "vcard.deck.overgrowth",
        VCardStarterDecks.DivineAscensionId => "vcard.deck.ascension",
        _ => null,
    };

    /// <summary>The catalogue key of the one line about how a starter deck plays, or null for any other deck.</summary>
    public static string? PlaysKey(string? deckId) => deckId switch
    {
        VCardStarterDecks.WaterTideId => "vcard.deck.tidecaller.plays",
        VCardStarterDecks.FireWildfireId => "vcard.deck.wildfire.plays",
        VCardStarterDecks.GrassOvergrowthId => "vcard.deck.overgrowth.plays",
        VCardStarterDecks.DivineAscensionId => "vcard.deck.ascension.plays",
        _ => null,
    };

    /// <summary>The menu picture of a starter deck in <c>Assets/UI/Menu</c> (<c>vcard/deck-water</c>), by its element.</summary>
    public static string Picture(string? deckId) => deckId switch
    {
        VCardStarterDecks.FireWildfireId or VCardStarterDecks.FireId => "vcard/deck-fire",
        VCardStarterDecks.GrassOvergrowthId => "vcard/deck-grass",
        VCardStarterDecks.DivineAscensionId => "vcard/deck-divine",
        _ => "vcard/deck-water",
    };

    /// <summary>Whether a deck id is one of the two first lists, which stay loadable by id but are no longer offered.</summary>
    public static bool IsRetired(string? deckId) => deckId is VCardStarterDecks.WaterId or VCardStarterDecks.FireId;
}
