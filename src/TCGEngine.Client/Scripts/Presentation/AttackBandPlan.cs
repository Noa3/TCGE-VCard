// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Edits grouping only. The selected server offer owns the attackers, defender and payment.</summary>
public sealed class AttackBandPlan
{
    private readonly PlayerView _view;
    private readonly LegalAction _offer;
    private readonly DeclareAttackersAction _attack;
    private readonly HashSet<CardInstanceId> _banders;
    private readonly List<HashSet<CardInstanceId>> _groups = [];

    public IReadOnlyList<CardInstanceId> Attackers => _attack.Attackers;
    public PlayerId Defender => _attack.Defender;
    public int GroupCount => _groups.Count;
    public int? ActiveGroup { get; private set; }
    public int GroupSize(int index) => _groups[index].Count;
    public int? Membership(CardInstanceId id)
    {
        var index = _groups.FindIndex(group => group.Contains(id));
        return index < 0 ? null : index;
    }

    private AttackBandPlan(PlayerView view, LegalAction offer, DeclareAttackersAction attack, HashSet<CardInstanceId> banders)
    {
        _view = view; _offer = offer; _attack = attack; _banders = banders;
    }

    public static AttackBandPlan? FromOffer(PlayerView view, LegalAction offer)
    {
        if (!IsAvailable(view, offer) || offer.Action is not DeclareAttackersAction { Attackers.Count: > 1, AttackBands: null } attack
            || attack.Player != view.Viewer || !attack.Defender.IsValid || offer.AttackBandingMembers is not { Count: > 0 } projected)
            return null;
        var attackers = attack.Attackers.ToHashSet();
        var banders = projected.ToHashSet();
        if (attackers.Count != attack.Attackers.Count || attackers.Any(id => !id.IsValid)
            || banders.Count != projected.Count || !banders.IsSubsetOf(attackers)) return null;
        return new(view, offer, attack, banders);
    }

    public bool IsCurrent(PlayerView view, LegalAction? offer) => ReferenceEquals(view, _view) && ReferenceEquals(offer, _offer)
        && IsAvailable(view, _offer);

    private static bool IsAvailable(PlayerView view, LegalAction offer) => view.Viewer.IsValid && view.Outcome is null
        && view.Phase == "Combat" && view.PhaseStep == "DeclareAttackers" && view.PendingDecisions.Count == 0
        && view.LegalActions.Any(current => ReferenceEquals(current, offer));

    public bool CanStartAnother => ActiveGroup.HasValue && _banders.Any(id => Membership(id) is null);

    public bool StartAnother()
    {
        if (!CanStartAnother) return false;
        ActiveGroup = null;
        return true;
    }

    public bool SelectGroup(int index)
    {
        if (index < 0 || index >= GroupCount) return false;
        ActiveGroup = index;
        return true;
    }

    public bool CanToggle(CardInstanceId id)
    {
        if (!Attackers.Contains(id)) return false;
        var membership = Membership(id);
        if (membership.HasValue) return membership == ActiveGroup;
        return _banders.Contains(id) || ActiveGroup is { } group && _groups[group].All(_banders.Contains);
    }

    public bool Toggle(CardInstanceId id)
    {
        if (!CanToggle(id)) return false;
        if (ActiveGroup is not { } index)
        {
            ActiveGroup = GroupCount;
            _groups.Add([id]);
            return true;
        }
        var band = _groups[index];
        if (band.Add(id)) return true;
        band.Remove(id);
        // If the last bander leaves, dissolve the group; its remaining creature still attacks.
        if (!band.Overlaps(_banders)) { _groups.RemoveAt(index); ActiveGroup = null; }
        return true;
    }

    public void Clear() { _groups.Clear(); ActiveGroup = null; }

    public bool TryBuild(PlayerView view, LegalAction? offer, out DeclareAttackersAction? action)
    {
        action = null;
        if (!IsCurrent(view, offer)) return false;
        if (GroupCount == 0) { action = _attack; return true; }
        action = _attack with { AttackBands = _groups.Select(group => (IReadOnlyList<CardInstanceId>)Attackers.Where(group.Contains).ToArray()).ToArray() };
        return true;
    }
}
