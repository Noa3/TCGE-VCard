// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    private sealed record PendingDeckInventory(string RequestId, long Version, long Generation,
        object Connection, string LobbyId, string GameId, string Format);
    private PendingDeckInventory? _pendingDeckInventory;
    private string _lastDeckInventoryContext = string.Empty;

    private async Task RequestPrivateDeckInventoryAsync(bool force = false)
    {
        var connection = _connection; var room = _model.Room;
        if (connection is null || !connection.IsConnected || !room.RequiresDeckAssignments || room.LobbyId.Length == 0) return;
        var context = $"{_connectionGeneration}:{room.LobbyId}:{room.GameId}:{room.GameFormat}";
        if (!force && context == _lastDeckInventoryContext) return;
        _lastDeckInventoryContext = context;
        var id = "inventory-" + NewId();
        var pending = new PendingDeckInventory(id, ++_deckOfferRefreshVersion, _connectionGeneration,
            connection, room.LobbyId, room.GameId, room.GameFormat);
        _pendingDeckInventory = pending;
        try { await connection.SendAsync(new RefreshDeckInventoryMessage { RequestId = id, LobbyId = room.LobbyId }); }
        catch (Exception)
        {
            if (ReferenceEquals(_pendingDeckInventory, pending)) { _pendingDeckInventory = null; _lastDeckInventoryContext = string.Empty; }
        }
    }

    private void ApplyPrivateDeckInventory(DeckInventoryMessage message)
    {
        var pending = _pendingDeckInventory;
        if (pending is null || pending.RequestId != message.RequestId) return;
        _pendingDeckInventory = null;
        if (_closing || !IsInsideTree() || _connection is not { IsConnected: true }
            || !ReferenceEquals(pending.Connection, _connection) || pending.Generation != _connectionGeneration
            || pending.Version != _deckOfferRefreshVersion || pending.LobbyId != _model.Room.LobbyId
            || pending.GameId != _model.Room.GameId || pending.Format != _model.Room.GameFormat
            || message.LobbyId != pending.LobbyId || message.GameId != pending.GameId || message.GameFormat != pending.Format
            || message.Decks is null || message.Decks.Any(string.IsNullOrWhiteSpace)
            || message.Decks.Distinct(StringComparer.Ordinal).Count() != message.Decks.Count) return;
        _model.ApplyAvailableDecks(message.Decks);
        _model.ApplyDeckNames(message.DeckNames);
        if (_roomScreen is not null && IsInstanceValid(_roomScreen) && _roomScreen.IsInsideTree() && !_roomScreen.IsQueuedForDeletion())
            _roomScreen.Apply(_model);
    }
}
