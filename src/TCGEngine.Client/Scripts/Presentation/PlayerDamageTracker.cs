// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public readonly record struct PlayerDamagePulse(PlayerId Player, long Amount);

/// <summary>Consumes processed, source-free damage totals; never estimates damage from LP deltas.</summary>
public sealed class PlayerDamageTracker
{
    private readonly Dictionary<PlayerId, PlayerDamageTotal> _totals = new();
    private string? _epoch, _score;
    private PlayerId? _viewer;
    private PlayerId[] _players = [];
    private long _sequence;
    public bool ResetPresentation { get; private set; } = true;

    public void Reset()
    {
        _epoch = _score = null; _viewer = null; _sequence = 0; _totals.Clear(); _players = [];
        ResetPresentation = true;
    }

    public IReadOnlyList<PlayerDamagePulse> Observe(PlayerView view, bool baseline = false)
    {
        ResetPresentation = false;
        if (view.Outcome is not null || view.PlayerDamage is not { Totals: not null } feed
            || !Guid.TryParseExact(feed.Epoch, "N", out _) || feed.Sequence < 0
            || view.Players.Select(player => player.Id).Distinct().Count() != view.Players.Count
            || feed.Totals.Any(total => total is null || total.FirstSequence <= 0 || total.FirstSequence > total.Sequence
                || total.Sequence > feed.Sequence || total.Amount <= 0
                || view.Players.Where(player => player.Id == total.Player).ToArray() is not [{ HasLost: false } row]
                || !(row.ScoreIsPublic || row.Id == view.Viewer))
            || feed.Totals.Select(total => total.Player).Distinct().Count() != feed.Totals.Count)
        { Reset(); return []; }
        var players = view.Players.Select(player => player.Id).OrderBy(player => player.Value).ToArray();
        var reset = baseline || _epoch != feed.Epoch || _viewer != view.Viewer || _score != view.Score.Id || !_players.SequenceEqual(players);
        if (!reset && feed.Sequence < _sequence) return [];
        if (!reset && feed.Sequence == _sequence)
        {
            foreach (var player in _totals.Keys.Where(player => feed.Totals.All(total => total.Player != player)).ToArray()) _totals.Remove(player);
            return [];
        }
        if (!reset && feed.Totals.Any(total => _totals.TryGetValue(total.Player, out var old)
            && old.FirstSequence == total.FirstSequence && (total.Amount < old.Amount || total.Sequence < old.Sequence)))
        { Reset(); return []; }
        var pulses = new List<PlayerDamagePulse>();
        if (!reset && feed.Sequence > _sequence)
            foreach (var total in feed.Totals.Where(total => total.Sequence > _sequence))
            {
                var amount = _totals.TryGetValue(total.Player, out var old) && old.FirstSequence == total.FirstSequence
                    ? total.Amount - old.Amount : total.FirstSequence > _sequence ? total.Amount : 0;
                if (amount > 0) pulses.Add(new(total.Player, amount));
            }
        _epoch = feed.Epoch; _score = view.Score.Id; _viewer = view.Viewer; _players = players; _sequence = feed.Sequence;
        _totals.Clear(); foreach (var total in feed.Totals) _totals[total.Player] = total;
        ResetPresentation = reset;
        return pulses;
    }
}
