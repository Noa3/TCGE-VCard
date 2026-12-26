// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The way a player reaches VCard card pictures: a button under the deck choice of a VCard room.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why here and not in the lobby's deck list.</b> The lobby's picture buttons are built from
/// <c>/decks/details</c>, which describes the decks of another game's pool only; VCard's starter decks never
/// appear there, so the download the client can do had no button a player could press (found in review). The
/// room knows its game, and the client knows the VCard starter decks from the module it is built with - the
/// same lists the server deals - so the button needs no server change.
/// </para>
/// <para>
/// <b>A starter deck, or a deck this client uploaded.</b> An uploaded deck's cards are known to the server, not to
/// this screen; the client remembers the cards of a deck it sent itself, under the id the server answered with
/// (<see cref="VCardDeckCards"/>). For any other deck the button stays hidden rather than offering a list that
/// might not be the deck. Nothing is downloaded on press: the picture dialog shows the plan and waits for the
/// player's confirmation, as it does for every game.
/// </para>
/// </remarks>
public partial class RoomScreen
{
    public event Action<string>? VCardPicturesRequested;

    /// <summary>The cards of a VCard deck id this client knows: a starter deck or one it uploaded; null otherwise.</summary>
    public Func<string, IReadOnlyList<string>?> VCardDeckCards { get; set; } =
        deck => VCardOffer.DeckLists().TryGetValue(deck, out var cards) ? cards : null;
    private Button _vcardPictures = null!;

    private void CreateVCardPictures(Container parent)
    {
        _vcardPictures = Button("", "VCardDeckPictures");
        _vcardPictures.Visible = false;
        parent.AddChild(_vcardPictures);
        _vcardPictures.Pressed += () =>
        {
            if (IsInsideTree() && VCardPictureDeck() is { } deck) VCardPicturesRequested?.Invoke(deck);
        };
    }

    /// <summary>The player's confirmed deck in this VCard room when its cards are known here, or null.</summary>
    private string? VCardPictureDeck()
    {
        if (!string.Equals(_room.GameId, VCardOffer.GameId, StringComparison.Ordinal)) return null;
        var deck = Mine?.DeckId;
        return deck is not null && VCardDeckCards(deck) is { Count: > 0 } ? deck : null;
    }

    /// <summary>Called with every refresh of the room's actions, after the deck choice is in line with the seat.</summary>
    private void RefreshVCardPictures()
    {
        var deck = VCardPictureDeck();
        _vcardPictures.Visible = deck is not null;
        if (deck is null) return;
        var cards = VCardDeckCards(deck)!.Distinct(StringComparer.Ordinal).Count();
        _vcardPictures.Text = UiLocalization.Text("room.vcard_pictures", cards);
        _vcardPictures.TooltipText = UiLocalization.Text("room.vcard_pictures_help");
    }
}
