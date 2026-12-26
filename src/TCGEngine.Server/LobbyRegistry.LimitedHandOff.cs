// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

/// <summary>
/// The hand-off of a Limited event's player into the match room of a pairing.
/// </summary>
/// <remarks>
/// A client knows which room seat is its own from the room's <see cref="LobbyView"/> (<c>LobbyView.Seats</c>, by
/// session id) and sends its actions with that room's id. A plain room tells its players by the
/// <see cref="LobbyStateMessage"/> that answers their join; an event's player never sent a join - the event seated
/// them - so the room is announced to them here, once, before its first view. The room is private and its view is
/// the same public lobby view every member of an ordinary room receives; nothing of another seat's pool or deck is
/// in it.
/// </remarks>
public sealed partial class LobbyRegistry
{
    /// <summary>Sends each seated human the started room's lobby view, so the client opens it as its own table.</summary>
    private static void AnnounceLimitedMatchRoom(MatchRoom room, IReadOnlyList<Session> humans)
    {
        if (humans.Count == 0)
            return;
        var lobby = room.Snapshot();
        foreach (var player in humans)
        {
            if (player.Sink is not { } sink)
                continue;
            try
            {
                sink.Send(new LobbyStateMessage { Lobby = lobby });
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                ServerFaultDiagnostics.Report(ServerFaultStage.RegistryFaultNotification, error);
            }
        }
    }
}
