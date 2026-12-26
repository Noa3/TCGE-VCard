// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

public sealed partial class LobbyRegistry
{
    /// <summary>
    /// The number of seats <c>CreateLobby</c> gives a room of this arrangement: a duel two, a 2v2 table four, every other arrangement the requested count. A
    /// client that sends one entry per seat (a game's choice per seat) asks this
    /// instead of keeping its own copy of the rule.
    /// </summary>
    /// <param name="format">The arrangement (<see cref="LobbyFormat"/>).</param>
    /// <param name="leaderRules">Whether the room asks for the leader-card rules.</param>
    /// <param name="teams">Whether the room asks for teams.</param>
    /// <param name="requested">The seat count the client requests (<c>MaxPlayers</c>).</param>
    public static int SeatsOf(string format, bool leaderRules, bool teams, int requested) =>
        SeatCountFor(format, leaderRules, teams, requested);
}
