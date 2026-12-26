// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Cosmetic telemetry bounded by retained target instances, separate from deterministic rules.</summary>
internal sealed class CardDamageHistory
{
    private const int Capacity = 32;
    private readonly object _gate = new();
    private readonly Dictionary<PlayerId, ViewerHistory> _viewers = new();
    private string _epoch = Guid.NewGuid().ToString("N");

    public void Record(MatchState state, IGameRules rules, CardInstanceId target, int amount)
    {
        var card = state.Cards.Get(target);
        if (amount <= 0 || card.IsFaceDown || !IsBoard(card.Zone.Kind))
            return;

        lock (_gate)
        {
            foreach (var player in state.Players)
            {
                // Authorization belongs to the occurrence, not a later reveal of its target.
                if (!rules.CanSeeCard(state, player.Id, card))
                    continue;
                if (!_viewers.TryGetValue(player.Id, out var history))
                    _viewers[player.Id] = history = new ViewerHistory();

                var sequence = ++history.Sequence;
                history.Events.Add(new CardDamageCue(sequence, target, amount));
                history.Totals[target] = history.Totals.TryGetValue(target, out var previous)
                    ? previous with { Sequence = sequence, Amount = previous.Amount + amount }
                    : new CardDamageTotal(sequence, sequence, target, amount);
                if (history.Events.Count > Capacity)
                    history.Events.RemoveAt(0);
            }
        }
    }

    public CardDamageFeedView Build(MatchState state, PlayerId viewer, IGameRules rules,
        IReadOnlyList<CardView> known)
    {
        lock (_gate)
        {
            if (!_viewers.TryGetValue(viewer, out var history))
                return new CardDamageFeedView(_epoch, 0, Array.Empty<CardDamageCue>())
                { Totals = Array.Empty<CardDamageTotal>() };

            var disclosed = known.Select(card => card.Id).ToHashSet();
            // Revoked cues are removed, not temporarily filtered and resurrected on a reveal.
            history.Events.RemoveAll(cue => !disclosed.Contains(cue.Target) ||
                !CanRetain(state, viewer, rules, cue.Target));
            foreach (var target in history.Totals.Keys.ToArray())
                if (!disclosed.Contains(target) || !CanRetain(state, viewer, rules, target))
                    history.Totals.Remove(target);
            return new CardDamageFeedView(_epoch, history.Sequence, history.Events.ToArray())
            { Totals = history.Totals.Values.ToArray() };
        }
    }

    public void RevokeConcealedTarget(MatchState state, IGameRules rules, CardInstanceId target)
    {
        lock (_gate)
        {
            foreach (var (viewer, history) in _viewers)
                if (!CanRetain(state, viewer, rules, target))
                {
                    history.Events.RemoveAll(cue => cue.Target == target);
                    history.Totals.Remove(target);
                }
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _viewers.Clear();
            _epoch = Guid.NewGuid().ToString("N");
        }
    }

    private static bool CanRetain(MatchState state, PlayerId viewer, IGameRules rules, CardInstanceId target)
    {
        var card = state.Cards.TryGet(target);
        return card is not null && !card.IsFaceDown &&
            card.Zone.Kind is not (ZoneKind.Hand or ZoneKind.Library or ZoneKind.ExtraDeck or ZoneKind.SideDeck) &&
            rules.CanSeeCard(state, viewer, card);
    }

    private static bool IsBoard(ZoneKind kind) => kind is ZoneKind.Battlefield or ZoneKind.MonsterZone or
        ZoneKind.ExtraMonsterZone or ZoneKind.FieldZone or ZoneKind.SpellTrapZone or ZoneKind.Base;

    private sealed class ViewerHistory
    {
        public long Sequence { get; set; }
        public List<CardDamageCue> Events { get; } = new();
        // At most one retained accumulator per card instance, not an unbounded hit queue.
        public Dictionary<CardInstanceId, CardDamageTotal> Totals { get; } = new();
    }
}
