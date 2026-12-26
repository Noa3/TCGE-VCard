// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Per-viewer cumulative cosmetic history, bounded by seated recipients rather than past gains.</summary>
internal sealed class LifeGainHistory
{
    private sealed class ViewerHistory
    {
        public long Sequence;
        public readonly Dictionary<PlayerId, LifeGainTotal> Totals = new();
    }
    private readonly object _gate = new();
    private readonly Dictionary<PlayerId, ViewerHistory> _viewers = new();
    private string _epoch = Guid.NewGuid().ToString("N");

    public void Record(MatchState state, IScoreSystem score, PlayerId target, long amount)
    {
        if (!score.SupportsLifeGainPresentation || amount <= 0 || state.Player(target).HasLost) return;
        lock (_gate)
        {
            if (_viewers.Values.Any(history => history.Sequence == long.MaxValue
                || history.Totals.TryGetValue(target, out var total) && total.Amount > long.MaxValue - amount)) ResetLocked();
            foreach (var viewer in state.Players)
            {
                if (viewer.Id != target && !score.IsPublic)
                {
                    if (_viewers.TryGetValue(viewer.Id, out var old)) old.Totals.Remove(target);
                    continue;
                }
                if (!_viewers.TryGetValue(viewer.Id, out var history)) _viewers[viewer.Id] = history = new ViewerHistory();
                var sequence = ++history.Sequence;
                history.Totals[target] = history.Totals.TryGetValue(target, out var previous)
                    ? previous with { Sequence = sequence, Amount = previous.Amount + amount }
                    : new LifeGainTotal(sequence, sequence, target, amount);
            }
        }
    }

    public LifeGainFeedView? Build(PlayerId viewer, IScoreSystem score, IReadOnlyList<PlayerViewEntry> players)
    {
        lock (_gate)
        {
            if (!score.SupportsLifeGainPresentation) { _viewers.Remove(viewer); return null; }
            if (!_viewers.TryGetValue(viewer, out var history)) return new(_epoch, 0, Array.Empty<LifeGainTotal>());
            foreach (var target in history.Totals.Keys.ToArray())
                if (players.Where(player => player.Id == target).ToArray() is not [{ HasLost: false } row]
                    || !(row.ScoreIsPublic || row.Id == viewer)) history.Totals.Remove(target);
            return new(_epoch, history.Sequence, Array.AsReadOnly(history.Totals.Values.ToArray()));
        }
    }

    public void Reset() { lock (_gate) ResetLocked(); }
    private void ResetLocked() { _viewers.Clear(); _epoch = Guid.NewGuid().ToString("N"); }
}
