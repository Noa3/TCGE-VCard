// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Server;

namespace TCGEngine.Client;

public partial class App
{
    private PlayerChat? _chatPanel;
    private void ForgetChat()
    {
        if (_chatPanel is not null && IsInstanceValid(_chatPanel))
        { _chatPanel.GetParent()?.RemoveChild(_chatPanel); _chatPanel.QueueFree(); }
        _chatPanel = null;
    }
    private void ShowChat(Control parent, string? roomId)
    {
        parent = parent switch { LobbyScreen lobby => lobby.ChatHost, RoomScreen room => room.ChatHost, _ => parent };
        if (_chatPanel is not null && IsInstanceValid(_chatPanel) && _chatPanel.IsInsideTree()
            && (_chatPanel.GetParent() == parent || parent is MatchScreen && parent.IsAncestorOf(_chatPanel))
            && _chatPanel.RoomId == roomId) return;
        if (_chatPanel is not null && IsInstanceValid(_chatPanel) && _chatPanel.RoomId == roomId)
        {
            _chatPanel.GetParent()?.RemoveChild(_chatPanel); parent.AddChild(_chatPanel);
            _ = ReadPlayerChat(roomId); return;
        }
        if (_chatPanel is not null && IsInstanceValid(_chatPanel))
        { _chatPanel.GetParent()?.RemoveChild(_chatPanel); _chatPanel.QueueFree(); }
        _chatPanel = new PlayerChat { RoomId = roomId };
        parent.AddChild(_chatPanel);
        _chatPanel.SendRequested += message => _ = SendPlayerChat(message);
        _ = ReadPlayerChat(roomId);
    }
    private async Task ReadPlayerChat(string? roomId)
    {
        try
        {
            if (_connection is not null && _connection.IsConnected)
                await _connection.SendAsync(new ReadChatMessage { RoomId = roomId, RequestId = NewId() });
        }
        catch (Exception)
        {
            if (_chatPanel is not null && IsInstanceValid(_chatPanel))
                _chatPanel.SetStatus(UiLocalization.Text("chat.history_load_failed"));
        }
    }
    /// <summary>Asks the server for the lobby chat's player list.</summary>
    private async Task RequestLobbyUsers()
    {
        try
        {
            if (_connection is { IsConnected: true } && _model.SessionId.Length > 0)
                await _connection.SendAsync(new ListLobbyUsersMessage
                {
                    RequestId = NewId(),
                    SessionId = _model.SessionId,
                });
        }
        catch (Exception)
        {
            // The list is an aid to the chat, not the chat itself. A missed poll is retried by the
            // screen; reporting it would put a network error over a sentence the player just read.
        }
    }
    private async Task SendPlayerChat(SendChatMessage message)
    {
        var target = _chatPanel;
        try
        {
            if (_connection is null || !_connection.IsConnected) throw new InvalidOperationException(UiLocalization.Text("common.not_connected"));
            await _connection.SendAsync(message);
        }
        catch (Exception)
        {
            if (target is not null && IsInstanceValid(target)) target.Reject(message.RequestId, UiLocalization.Text("chat.send_failed"));
        }
    }
}
