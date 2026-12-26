// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Edits the amounts of a current joint offer. Only the server determines combined lethal.</summary>
internal sealed class CombatDamageBatchSelection
{
    private readonly PlayerView _view;
    private readonly LegalAction _offer;
    private readonly AssignCombatDamageBatchAction _batch;
    public IReadOnlyList<SourceAllocation> Sources { get; }
    public bool Complete => Sources.All(source => source.Assigned == source.Total);

    private CombatDamageBatchSelection(PlayerView view, LegalAction offer, AssignCombatDamageBatchAction batch, SourceAllocation[] sources)
    {
        _view = view; _offer = offer; _batch = batch; Sources = sources;
    }

    public static CombatDamageBatchSelection? FromOffer(PlayerView view, LegalAction offer)
    {
        if (offer is not { Action: AssignCombatDamageBatchAction { AssignmentTime: >= 0, Allocations.Count: >= 2 } batch,
            BatchSpill: { Defender.IsValid: true, Sources.Count: > 0 } spill } || !BandingDamageSelection.IsAuthorized(view, offer)
            || !view.Players.Any(player => player.Id == spill.Defender && !player.HasLost)) return null;
        var spillSources = spill.Sources.ToHashSet();
        if (spillSources.Count != spill.Sources.Count) return null;
        var seen = new HashSet<CardInstanceId>();
        var sources = new SourceAllocation[batch.Allocations.Count];
        for (var i = 0; i < sources.Length; i++)
        {
            var allocation = batch.Allocations[i];
            if (allocation is not { Attacker.IsValid: true, Blockers.Count: > 0, DamageToBlockers: { } amounts,
                DamageToPlayer: 0, Defender.IsValid: false } || !seen.Add(allocation.Attacker)
                || amounts.Count != allocation.Blockers.Count || amounts.Any(amount => amount < 0)
                || allocation.Blockers.Any(id => !id.IsValid || id == allocation.Attacker)
                || allocation.Blockers.Distinct().Count() != allocation.Blockers.Count) return null;
            var total = amounts.Sum(amount => (long)amount);
            if (total is <= 0 or > int.MaxValue) return null;
            sources[i] = new(allocation, (int)total, spillSources.Contains(allocation.Attacker) ? spill.Defender : PlayerId.None);
        }
        return spillSources.IsSubsetOf(seen) ? new(view, offer, batch, sources) : null;
    }

    public bool IsCurrent(PlayerView view, LegalAction? offer) => ReferenceEquals(view, _view) && ReferenceEquals(offer, _offer)
        && BandingDamageSelection.IsAuthorized(view, _offer);

    public bool TryBuild(PlayerView view, LegalAction? offer, out AssignCombatDamageBatchAction? command)
    {
        command = null;
        if (!IsCurrent(view, offer) || !Complete) return false;
        command = _batch with { Allocations = Sources.Select(source => source.Build()).ToArray() };
        return true;
    }

    internal sealed class SourceAllocation
    {
        private readonly CombatDamageAllocation _allocation;
        private readonly PlayerId _defender;
        private readonly int[] _amounts;
        public CardInstanceId Source => _allocation.Attacker;
        public int Total { get; }
        public long Assigned => _amounts.Sum(amount => (long)amount);
        public int Count => _amounts.Length;

        public SourceAllocation(CombatDamageAllocation allocation, int total, PlayerId defender)
        {
            _allocation = allocation;
            Total = total;
            _defender = defender;
            _amounts = defender.IsValid ? [.. allocation.DamageToBlockers, 0] : allocation.DamageToBlockers.ToArray();
        }

        public int Amount(int index) => _amounts[index];
        public void SetAmount(int index, int amount)
        {
            if (amount >= 0 && amount <= Total) _amounts[index] = amount;
        }

        public string Recipient(PlayerView view, int index, Func<string, object[], string> text) => index < _allocation.Blockers.Count
            ? BandingDamageSelection.CreatureLabel(view, _allocation.Blockers[index], text)
            : BandingDamageSelection.PlayerLabel(view, _defender, text);

        public CombatDamageAllocation Build()
        {
            var spill = _defender.IsValid ? _amounts[^1] : 0;
            return _allocation with { DamageToBlockers = _amounts[.._allocation.Blockers.Count], DamageToPlayer = spill,
                Defender = spill > 0 ? _defender : PlayerId.None };
        }
    }
}
