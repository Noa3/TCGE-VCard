// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Server;

public sealed partial class MatchRoom
{
    // Cosmetics belong to a seat in this room, never to match state or its replay.
    private readonly Dictionary<int, CardBackView> _cardBacks = new();
    private readonly Dictionary<int, Dictionary<string, string>> _cardBackRequests = new();
    // A held seat survives socket replacement. Its traffic budget must survive it too.
    private readonly Dictionary<int, (ChatQuota Requests, ChatQuota Uploads)> _cardBackQuotas = new();

    private (ChatQuota Requests, ChatQuota Uploads) GetCardBackQuotas(int seat)
    {
        if (!_cardBackQuotas.TryGetValue(seat, out var quotas))
        {
            quotas = (new ChatQuota(2, 1), new ChatQuota(1, 2));
            _cardBackQuotas.Add(seat, quotas);
        }
        return quotas;
    }

    private bool IsCardBackMember(Session session) => session.LobbyId == LobbyId
        && session.Sink is not null && _sinks.TryGetValue(session.Id, out var sink)
        && ReferenceEquals(sink, session.Sink)
        && _seats.Any(s => s.SessionId == session.Id && !s.IsBot && s.Connected);

    public bool TryReadCardBacks(Session session, out CardBacksMessage? state, out string? error)
    {
        lock (_gate)
        {
            state = null; error = "Card-back access denied.";
            if (!IsCardBackMember(session)) return false;
            var seat = _seats.Single(s => s.SessionId == session.Id);
            if (!GetCardBackQuotas(seat.Index).Requests.TryTake())
            { error = "Card-back request rate limit: please wait."; return false; }
            state = CardBackSnapshot(); error = null; return true;
        }
    }

    public bool TrySetCardBack(Session session, string requestId, byte[]? rgb,
        out CardBacksMessage? state, out string? error)
    {
        lock (_gate)
        {
            state = null; error = "Card-back access denied.";
            if (!IsCardBackMember(session)) return false;
            if (rgb is not null && !CardBackPixels.IsValid(rgb))
            { error = "A card back must contain exactly the fixed RGB8 pixel payload."; return false; }
            if (string.IsNullOrEmpty(requestId) || requestId.Length > 128)
            { error = "A bounded card-back request ID is required."; return false; }
            var seat = _seats.Single(s => s.SessionId == session.Id);
            var quotas = GetCardBackQuotas(seat.Index);
            if (!quotas.Requests.TryTake())
            { error = "Card-back request rate limit: please wait."; return false; }
            // Copy before hashing: caller-owned bytes must not change the accepted image.
            var owned = rgb?.ToArray();
            var hash = owned is null ? string.Empty : CardBackPixels.Hash(owned);
            if (!_cardBackRequests.TryGetValue(seat.Index, out var requests))
                _cardBackRequests[seat.Index] = requests = new(StringComparer.Ordinal);
            if (requests.TryGetValue(requestId, out var prior))
            {
                if (prior != hash)
                { error = "That card-back request ID was already used for a different image."; return false; }
                state = CardBackSnapshot(); error = null; return true;
            }
            var current = _cardBacks.GetValueOrDefault(seat.Index)?.Hash ?? string.Empty;
            if (current != hash)
            {
                if (!quotas.Uploads.TryTake())
                { error = "Card-back upload rate limit: please wait."; return false; }
                if (owned is null) _cardBacks.Remove(seat.Index);
                else _cardBacks[seat.Index] = new CardBackView(new PlayerId(seat.Index), hash, owned);
                BroadcastCardBacks();
            }
            // Bounded replay suppression: retries cannot restore a superseded image.
            if (requests.Count >= 32) requests.Remove(requests.Keys.First());
            requests.Add(requestId, hash);
            state = CardBackSnapshot(); error = null; return true;
        }
    }

    private CardBacksMessage CardBackSnapshot() => new()
    {
        LobbyId = LobbyId,
        Backs = _cardBacks.OrderBy(pair => pair.Key)
            .Select(pair => pair.Value with { Rgb = pair.Value.Rgb.ToArray() }).ToArray(),
    };

    private void BroadcastCardBacks()
    {
        foreach (var seat in _seats.Where(s => !s.IsBot && s.Connected && s.SessionId is not null))
            if (_sinks.TryGetValue(seat.SessionId!, out var sink)) sink.Send(CardBackSnapshot());
    }

    private void RetireCardBack(int seat)
    {
        _cardBackQuotas.Remove(seat);
        _cardBackRequests.Remove(seat);
        if (_cardBacks.Remove(seat)) BroadcastCardBacks();
    }
}
