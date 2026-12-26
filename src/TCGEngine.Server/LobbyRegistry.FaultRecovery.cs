// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

public sealed partial class LobbyRegistry
{
    /// <summary>Quarantines an unsafe match and releases its sessions without reading the failed engine.</summary>
    private void CloseFaultedRoom(MatchRoom room)
    {
        if (!_rooms.TryRemove(room.LobbyId, out _)) return;

        var affected = _sessions.Values.Where(session => session.LobbyId == room.LobbyId).ToArray();
        // Release every membership before notifying any connection. In particular, do not call
        // Leave/BroadcastViews on a match which may have been partially changed by a legacy bot.
        foreach (var session in affected)
        {
            session.LobbyId = null;
            _rejoinedDecks.Remove(session);
        }
        foreach (var session in affected)
        {
            try
            {
                // Bind departure and public reason in one packet; neither can outlive its room context.
                session.Sink?.Send(new LobbyStateMessage
                {
                    Lobby = LobbyView.Empty,
                    ClosedLobbyId = room.LobbyId,
                    CloseReason = LobbyStateMessage.ServerFaultCloseReason,
                });
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // A failed connection must not strand the other members or stop the registry pump.
                ServerFaultDiagnostics.Report(ServerFaultStage.RegistryFaultNotification, error);
            }
        }
    }
}
