// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Runtime.CompilerServices;

namespace TCGEngine.Server;

public sealed partial class LobbyRegistry
{
    private sealed record RejoinedDeckGrant(MatchRoom Room, string DeckId);
    private readonly ConditionalWeakTable<Session, RejoinedDeckGrant> _rejoinedDecks = new();

    private void RestoreRejoinedDeckAccess(Session session, MatchRoom room, string deckId)
    {
        if (!_ownedUploads.ContainsKey(deckId)) return;
        // A seat token proves access to this assigned deck at this table, not ownership
        // of the previous session's whole library or its durable storage principal.
        lock (_ownedUploadGate)
        {
            _rejoinedDecks.Remove(session);
            _rejoinedDecks.Add(session, new RejoinedDeckGrant(room, deckId));
        }
    }

    private bool HasRejoinedDeckAccess(Session session, string deckId) =>
        IsLiveSession(session) && _rejoinedDecks.TryGetValue(session, out var grant)
        && grant.DeckId == deckId && session.LobbyId == grant.Room.LobbyId
        && _rooms.TryGetValue(grant.Room.LobbyId, out var current) && ReferenceEquals(current, grant.Room);

    private bool CanUsePersonalDeck(Session session, string deckId) =>
        OwnsDeck(session, deckId) || HasRejoinedDeckAccess(session, deckId);

    private string RejoinedDeckFor(Session session, string game, string format) =>
        _rejoinedDecks.TryGetValue(session, out var grant) && HasRejoinedDeckAccess(session, grant.DeckId)
        && _ownedUploads.TryGetValue(grant.DeckId, out var upload) && upload.Game == game && upload.Format == format
            ? grant.DeckId : string.Empty;
}
