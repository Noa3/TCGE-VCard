// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Server;

namespace TCGEngine.Client.Model;

public sealed partial class ClientModel
{
    /// <summary>Bound departures may retire only their exact current room; ordinary legacy updates remain compatible.</summary>
    public bool AcceptsRoomState(LobbyStateMessage message)
    {
        if (message.Lobby?.LobbyId is null) return false;
        if (message.ClosedLobbyId is null) return message.CloseReason is null;
        return !string.IsNullOrWhiteSpace(message.ClosedLobbyId)
            && message.Lobby.LobbyId.Length == 0
            && string.Equals(Room.LobbyId, message.ClosedLobbyId, StringComparison.Ordinal);
    }
}
