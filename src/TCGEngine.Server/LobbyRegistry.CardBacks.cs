// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

public sealed partial class LobbyRegistry
{
    public bool TryReadCardBacks(Session session, string lobbyId, out CardBacksMessage? state, out string? error)
    {
        state = null; error = "Card-back access denied.";
        return IsLiveSession(session) && !string.IsNullOrEmpty(lobbyId)
            && GetRoom(lobbyId)?.TryReadCardBacks(session, out state, out error) == true;
    }

    public bool TrySetCardBack(Session session, string lobbyId, string requestId, byte[]? rgb,
        out CardBacksMessage? state, out string? error)
    {
        state = null; error = "Card-back access denied.";
        return IsLiveSession(session) && !string.IsNullOrEmpty(lobbyId)
            && GetRoom(lobbyId)?.TrySetCardBack(session, requestId, rgb, out state, out error) == true;
    }

}
