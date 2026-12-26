// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The card lists of VCard decks this client uploaded into a room, so the room can offer their pictures.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the client keeps them.</b> A room learns an uploaded deck's id and name from the server, never its cards
/// (the server's deck details describe another game's pool only). The room's "Load card pictures" button therefore knew
/// only the four starter decks. The client sent the deck's text itself, so it can read that text the way the server
/// does (<see cref="VCardDeckSource"/>, the reader of the workshop) and remember the cards under the id the server
/// answered with - for exactly that request, matched by its request id.
/// </para>
/// <para>
/// <b>Only what was answered.</b> A text is remembered when its request is sent and kept under a deck id only when
/// the server's answer to that request names one; a refusal or a lost answer leaves nothing behind. The lists live
/// as long as the client runs; a deck uploaded from another client has no list here, and the button stays hidden
/// for it as before.
/// </para>
/// </remarks>
public partial class App
{
    private readonly Dictionary<string, (string Game, string Format, string Text)> _importTexts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<string>> _uploadedVCardDecks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<CardImageKey>> _uploadedVCardVersions = new(StringComparer.Ordinal);

    /// <summary>The own pictures of the versions a VCard deck holds (<see cref="VCardVersions.OwnPicture"/>); empty for a deck without any.</summary>
    private IEnumerable<CardImageKey> VCardVersionPictures(string deckId) =>
        VCardStarterDecks.Finishes(deckId) is { } finishes
            ? finishes.Select(entry => VCardVersions.OwnPicture(VCardPictureCatalogue.Value.Require(entry.Key), entry.Value)).OfType<CardImageKey>()
            : _uploadedVCardVersions.GetValueOrDefault(deckId, Array.Empty<CardImageKey>());

    /// <summary>Called when an import request leaves for the room: its text, for the answer to name.</summary>
    private void RememberImportText(string requestId, string text)
    {
        if (!string.Equals(_model.Room.GameId, VCardOffer.GameId, StringComparison.Ordinal)) return;
        // One request at a time is pending; older texts whose answer never came are not kept around.
        _importTexts.Clear();
        _importTexts[requestId] = (_model.Room.GameId!, _model.Room.GameFormat ?? string.Empty, text);
    }

    /// <summary>Called with the server's answer to an import: a VCard deck it took is remembered by its id.</summary>
    private void NoteUploadedDeck(string requestId, string deckId)
    {
        if (!_importTexts.Remove(requestId, out var sent) || deckId.Length == 0) return;
        if (VCardFormat.ByName(sent.Format) is not { } format) return;
        try
        {
            var builder = DeckFileLoadPolicy.Read(new VCardDeckSource(VCardPictureCatalogue.Value, format), sent.Text);
            _uploadedVCardVersions[deckId] = builder.Cards.SelectMany(id => builder.FinishCopies(id)
                .Select(copy => VCardVersions.OwnPicture(VCardPictureCatalogue.Value.Require(id), copy.Finish))).OfType<CardImageKey>().ToArray();
            _uploadedVCardDecks[deckId] = builder.Cards.SelectMany(id => Enumerable.Repeat(id, builder.CountOf(id))).ToArray();
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or OverflowException or InvalidOperationException)
        {
            // The server read a text this client cannot: no list is better than a guessed one.
        }
    }

    /// <summary>The cards of a VCard deck: a starter deck of the module, or one this client uploaded; null otherwise.</summary>
    internal IReadOnlyList<string>? VCardDeckCards(string deckId) =>
        VCardOffer.DeckLists().TryGetValue(deckId, out var starter) ? starter
        : _uploadedVCardDecks.TryGetValue(deckId, out var uploaded) ? uploaded : null;
}
