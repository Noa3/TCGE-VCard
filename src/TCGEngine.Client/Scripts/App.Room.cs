// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    private RoomScreen? _roomScreen;

    private void ShowRoom(string responseId = "")
    {
        var afterMatch = _matchOver is not null;
        _matchOver = null;
        if (_roomScreen is null || !IsInstanceValid(_roomScreen))
        {
            Clear();
            _roomScreen = new RoomScreen();
            _roomScreen.CommandRequested += command => _ = SendRoomCommandAsync(command);
            _roomScreen.CardBackRequested += ShowCardBackDialog;
            _roomScreen.DeckImportRequested += ShowDeckImportDialog;
            _roomScreen.VCardPicturesRequested += OpenVCardDeckPictures;
            _roomScreen.VCardDeckCards = VCardDeckCards;
            _roomScreen.BotDeckImportRequested += ShowBotDeckImportDialog;
            _roomScreen.DeckBuilderRequested += ShowDeckBuilder;
            _roomScreen.TakeSeatRequested += () => _ = BeitretenAsync(_model.Room);
            _screen.AddChild(_roomScreen);
        }
        _roomScreen.Apply(_model, responseId);
        // Back from a finished game at the same table: sit down again where the player sat (the seat kept its deck).
        if (afterMatch && _seatedAtEnd && _model.MySeat < 0 && !_model.Room.Started)
        {
            _seatedAtEnd = false;
            _ = BeitretenAsync(_model.Room);
        }
        else if (_deckAtEnd.Length > 0 && _model.MySeat >= 0 && !_model.Room.Started
            && _model.Room.Seats.FirstOrDefault(seat => seat.Index == _model.MySeat) is { DeckId.Length: 0 })
        {
            var deck = _deckAtEnd; _deckAtEnd = "";
            _ = SendRoomCommandAsync(new ChooseDeckMessage { RequestId = NewId(), LobbyId = _model.Room.LobbyId, DeckId = deck });
        }
        else if (_model.MySeat >= 0) _deckAtEnd = afterMatch ? _deckAtEnd : "";
        _ = RequestPrivateDeckInventoryAsync();
        if (_model.MySeat >= 0) ShowChat(_roomScreen, _model.Room.LobbyId);
        _status.Text = UiLocalization.Text("room.status_label", _model.Room.Name);
        _status.AddThemeColorOverride("font_color", Presentation.MatchStyle.Gold);
    }

    private async Task SendRoomCommandAsync(ClientMessage message)
    {
        var target = _roomScreen;
        try
        {
            if (_connection is null || !_connection.IsConnected) throw new InvalidOperationException(UiLocalization.Text("common.not_connected"));
            await _connection.SendAsync(message);
        }
        catch (Exception ex)
        {
            if (target is not null && IsInstanceValid(target) && target.IsInsideTree()) target.Reject(message.RequestId, ex.Message);
        }
    }
}
