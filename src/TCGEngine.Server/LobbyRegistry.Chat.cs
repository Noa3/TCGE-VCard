// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

public sealed partial class LobbyRegistry
{
    private readonly ChatChannel _lobbyChat = new();
    private readonly object _chatGate = new();

    /// <summary>
    /// Names the players in the main lobby for the chat's player list.
    /// </summary>
    /// <remarks>
    /// Lobby-only sessions, which is exactly who shares the lobby transcript. A player inside a room
    /// is not in that conversation and is not offered here; a client that showed them would promise a
    /// whisper this server has no channel to deliver. <c>SupportsWhispers</c> is false for the same
    /// reason - the own server has one public channel per room, not private messages.
    /// </remarks>
    public bool TryListUsers(Session session, out LobbyUsersMessage? state)
    {
        state = null;
        if (!IsLiveSession(session)) return false;

        var present = _sessions.Values
            .Where(candidate => IsLiveSession(candidate) && candidate.LobbyId is null)
            .ToList();
        var names = present
            .Select(candidate => candidate.DisplayName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var operators = present.Where(candidate => candidate.IsOperator).Select(candidate => candidate.DisplayName)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        state = new LobbyUsersMessage { Users = names, SupportsWhispers = false, Operators = operators.Count == 0 ? null : operators };
        return true;
    }

    public bool TryReadChat(Session session, string? roomId, out ChatStateMessage? state)
    {
        state = null;
        if (!IsLiveSession(session) || !session.ChatRequestQuota.TryTake()) return false;
        if (roomId is not null) return GetRoom(roomId)?.TryReadChat(session, out state) == true;
        lock (_chatGate)
        {
            if (session.LobbyId is not null) return false;
            state = new ChatStateMessage { Entries = _lobbyChat.Read() };
            return true;
        }
    }

    public bool TryChat(Session session, string? roomId, string requestId, string text,
        out ChatAcceptedMessage? ack, out string? error)
    {
        ack = null; error = "Chat access denied.";
        if (!IsLiveSession(session)) return false;
        if (!session.ChatRequestQuota.TryTake())
        { error = "Chat request rate limit: please wait."; return false; }
        if (roomId is not null)
        {
            var room = GetRoom(roomId);
            return room is not null && room.TryChat(session, requestId, text, out ack, out error);
        }
        lock (_chatGate)
        {
            if (session.LobbyId is not null) return false;
            if (!_lobbyChat.TrySend(session, requestId, text, out var entry, out var added, out error)) return false;
            ack = new ChatAcceptedMessage { RequestId = requestId, Sequence = entry!.Sequence, Notice = error };
            if (added)
            {
                var update = new ChatStateMessage { Entries = _lobbyChat.Read() };
                foreach (var recipient in _sessions.Values)
                    if (recipient.LobbyId is null && recipient.Sink is { } sink) sink.Send(update);
            }
            return true;
        }
    }
}
