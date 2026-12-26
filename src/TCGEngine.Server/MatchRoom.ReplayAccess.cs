// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

public sealed partial class MatchRoom
{
    private string[] _replayParticipantHashes = Array.Empty<string>();

    internal void RecordReplayParticipants(IReadOnlyList<(string SessionId, string OwnerHash)> sessions)
    {
        lock (_gate)
        {
            var participants = _seats.Where(seat => !seat.IsBot && seat.PlayerId.IsValid)
                .Select(seat => seat.SessionId).ToHashSet(StringComparer.Ordinal);
            _replayParticipantHashes = sessions.Where(session => participants.Contains(session.SessionId))
                .Select(session => session.OwnerHash).Distinct(StringComparer.Ordinal).ToArray();
        }
    }

    internal string[] ReplayParticipantHashes()
    {
        lock (_gate) return _replayParticipantHashes.ToArray();
    }

    internal bool CanReadSavedReplay(string sessionId, string name)
    {
        lock (_gate)
        {
            return ReplayPath is not null && Path.GetFileName(ReplayPath) == name && ResolveOutcome().Concluded
                && _seats.Any(seat => !seat.IsBot && seat.SessionId == sessionId && seat.PlayerId.IsValid);
        }
    }
}
