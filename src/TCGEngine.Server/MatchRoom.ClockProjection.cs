// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

public sealed partial class MatchRoom
{
    // Both callers hold the room lock. A requested view must carry the same
    // private transport metadata as a push, including after a seat rejoins.
    private ViewMessage WithClockFor(string sessionId, ViewMessage message)
    {
        var seat = _seats.FirstOrDefault(candidate => candidate.SessionId == sessionId);
        if (message.View is null || seat is null || !seat.PlayerId.IsValid) return message;
        var presence = PresenceFor(sessionId);
        return message with
        {
            TurnSecondsLeft = Uhr.Rest(seat.PlayerId),
            TurnLimitSeconds = Uhr.LimitSeconds,
            TurnClockEligible = Uhr.Ueberwacht && seat.Connected
                && IsWaitingOnHuman(out var owner) && owner == seat.PlayerId,
            Presence = presence,
        };
    }
}
