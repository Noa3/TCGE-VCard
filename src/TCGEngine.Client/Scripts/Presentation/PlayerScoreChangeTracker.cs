// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Short-lived differences between continuously authorized score snapshots, not damage or healing rules.</summary>
public sealed class PlayerScoreChangeTracker
{
    private sealed class Pulse(long amount)
    {
        public readonly long Amount = amount;
        public double Remaining = 1.5;
    }

    private readonly Dictionary<PlayerId, Pulse> _pulses = new();
    public long For(PlayerId player) => _pulses.TryGetValue(player, out var pulse) ? pulse.Amount : 0;
    public void Clear() => _pulses.Clear();

    public void Observe(PlayerView? before, PlayerView now, bool baseline = false)
    {
        if (baseline || before is null || before.Viewer != now.Viewer || now.TurnNumber < before.TurnNumber
            || before.Outcome is not null || now.Outcome is not null || before.Score.Id != now.Score.Id
            || now.Players.Select(p => p.Id).Distinct().Count() != now.Players.Count
            || before.Players.Select(p => p.Id).Distinct().Count() != before.Players.Count
            || !before.Players.Select(p => p.Id).OrderBy(id => id.Value).SequenceEqual(now.Players.Select(p => p.Id).OrderBy(id => id.Value)))
        {
            Clear();
            return;
        }
        foreach (var player in now.Players)
        {
            var previous = before.Players.Single(p => p.Id == player.Id);
            var oldScore = PlayerHudPresentation.Score(before, previous);
            var score = PlayerHudPresentation.Score(now, player);
            if (!oldScore.HasValue || !score.HasValue || player.HasLost || previous.HasLost)
            {
                _pulses.Remove(player.Id);
                continue;
            }
            var amount = PlayerHudPresentation.Delta(oldScore, score);
            // Unchanged snapshots and language/target refreshes must not extend the cue.
            if (amount != 0) _pulses[player.Id] = new Pulse(amount);
        }
    }

    /// <summary>Returns true only when visible captions expire; idle frames allocate nothing.</summary>
    public bool Advance(double seconds)
    {
        if (seconds <= 0 || !double.IsFinite(seconds)) return false;
        var expired = false;
        foreach (var pulse in _pulses.Values)
        {
            pulse.Remaining -= seconds;
            expired |= pulse.Remaining <= 0;
        }
        if (!expired) return false;
        foreach (var id in _pulses.Where(pair => pair.Value.Remaining <= 0).Select(pair => pair.Key).ToArray())
            _pulses.Remove(id);
        return true;
    }
}
