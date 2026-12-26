// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>Which card pictures the background loading asks for, in which order.</summary>
public static class VCardPicturePlan
{
    /// <summary>The key a card's usual picture is stored under (the one the table and the deck shelf ask for).</summary>
    public static CardImageKey KeyOf(VCardCard card) => new(card.Name, card.SetCode, card.CollectorNumber ?? string.Empty);

    /// <summary>
    /// The starter decks' cards, then the player's own decks' cards, then every other card by set and number, then the
    /// pictures of the versions those decks hold. Only cards the catalogue records an address for are named.
    /// </summary>
    /// <remarks>
    /// The other versions' pictures are more than half of all files (about 700 MB) and most players never see them: they load
    /// when one is looked at (<c>BackgroundPictureRunner.Promote</c>).
    /// </remarks>
    /// <param name="ownDecks">The card ids of each deck the player made; unknown ids are skipped.</param>
    /// <param name="ownVersions">The pictures of the versions in those decks.</param>
    public static IReadOnlyList<CardImageKey> Build(VCardCatalog catalogue, IEnumerable<IEnumerable<string>>? ownDecks = null, IEnumerable<CardImageKey>? ownVersions = null)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        var byId = catalogue.Cards.ToDictionary(card => card.Id, StringComparer.Ordinal);
        IEnumerable<CardImageKey> Usual(IEnumerable<string> ids) => ids.Where(byId.ContainsKey).Select(id => byId[id])
            .Where(card => VCardArtwork.UrlFor(card) is not null).Select(KeyOf);

        var starters = VCardStarterDecks.Decks().Values.Select(deck => deck.Select(entry => entry.Id)).ToList();
        var owned = (ownDecks ?? []).ToList();
        var rest = catalogue.Cards.Where(card => VCardArtwork.UrlFor(card) is not null)
            .OrderBy(card => card.SetCode, StringComparer.Ordinal)
            .ThenBy(card => int.TryParse(card.CollectorNumber, out var n) ? n : int.MaxValue)
            .ThenBy(card => card.CollectorNumber, StringComparer.Ordinal).Select(KeyOf);

        var starterVersions = VCardStarterDecks.Starters
            .SelectMany(id => VCardStarterDecks.Finishes(id) ?? new Dictionary<string, string>())
            .Where(entry => byId.ContainsKey(entry.Key))
            .Select(entry => VCardVersions.OwnPicture(byId[entry.Key], entry.Value)).OfType<CardImageKey>();

        return CardPicturePlan.Order([
            ..starters.Select(Usual), ..owned.Select(Usual), rest, starterVersions, ownVersions ?? []]);
    }
}
