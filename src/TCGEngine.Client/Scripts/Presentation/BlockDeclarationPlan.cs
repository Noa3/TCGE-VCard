// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Collections.ObjectModel;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>A snapshot-bound draft made from received offers or explicit draft options.</summary>
public sealed class BlockDeclarationPlan
{
    private readonly PlayerView _view;
    private readonly List<LegalAction> _choices = new();
    private readonly List<BlockAssignment> _assignments = new();
    private readonly Dictionary<CardInstanceId, int> _weights = new();
    public ReadOnlyCollection<LegalAction> Choices { get; }
    public ReadOnlyCollection<BlockAssignment> Assignments { get; }
    public BlockPlanOptions? Options { get; }
    public int AssignmentCount => Options is not null ? _assignments.Count
        : _choices.Sum(choice => ((DeclareBlockersAction)choice.Action).Assignments.Count);

    public BlockDeclarationPlan(PlayerView view)
    {
        _view = view;
        Choices = _choices.AsReadOnly();
        Assignments = _assignments.AsReadOnly();
        Options = OptionsFor(view);
        if (Options is not null)
            foreach (var blocker in Options.Attackers.SelectMany(attacker => attacker.Blockers))
                _weights.TryAdd(blocker.Blocker, blocker.RequirementWeight);
    }

    public static BlockPlanOptions? OptionsFor(PlayerView view) => view.LegalActions.FirstOrDefault(offer =>
        offer.Action is DeclareBlockersAction block && block.Player == view.Viewer && offer.BlockPlan is { Attackers.Count: > 0 })?.BlockPlan;

    public bool CanAdd(PlayerView view, LegalAction choice) => Options is null && TryCompose(view, _choices.Append(choice), out _);

    public bool TryAdd(PlayerView view, LegalAction choice)
    {
        if (!CanAdd(view, choice)) return false;
        _choices.Add(choice);
        return true;
    }

    public bool TryRemove(PlayerView view, LegalAction choice)
    {
        if (!IsCurrent(view)) return false;
        var index = _choices.FindIndex(current => ReferenceEquals(current, choice));
        if (index < 0) return false;
        _choices.RemoveAt(index);
        return true;
    }

    public IEnumerable<BlockAssignment> AvailablePairs(PlayerView view)
    {
        if (!IsCurrent(view) || Options is null) yield break;
        var assigned = _assignments.ToHashSet();
        var used = _assignments.Select(pair => pair.Blocker).ToHashSet();
        var counts = _assignments.GroupBy(pair => pair.Attacker).ToDictionary(group => group.Key, group => group.Count());
        foreach (var attacker in Options.Attackers)
        {
            if (counts.GetValueOrDefault(attacker.Attacker) >= attacker.Maximum) continue;
            foreach (var blocker in attacker.Blockers)
            {
                if (blocker.RequirementWeight == 0 && used.Contains(blocker.Blocker)) continue;
                var pair = new BlockAssignment(blocker.Blocker, attacker.Attacker);
                if (!assigned.Contains(pair)) yield return pair;
            }
        }
    }

    public bool TryAdd(PlayerView view, BlockAssignment pair)
    {
        if (!AvailablePairs(view).Contains(pair)) return false;
        _assignments.Add(pair);
        return true;
    }

    public bool TryRemove(PlayerView view, BlockAssignment pair) => IsCurrent(view) && _assignments.Remove(pair);

    public long DraftScore => _assignments.Sum(pair => (long)_weights[pair.Blocker]);

    public bool TryBuild(PlayerView view, out DeclareBlockersAction? declaration)
    {
        if (Options is null) return TryCompose(view, _choices, out declaration);
        declaration = null;
        if (!IsCurrent(view) || DraftScore != Options.RequiredScore) return false;
        foreach (var attacker in Options.Attackers)
        {
            var count = _assignments.Count(pair => pair.Attacker == attacker.Attacker);
            if (count != 0 && count < attacker.MinimumIfBlocked) return false;
        }
        // Draft metadata assists the player; only normal engine validation authorizes this intent.
        declaration = new DeclareBlockersAction { Player = view.Viewer, Assignments = _assignments.ToArray() };
        return true;
    }

    private bool IsCurrent(PlayerView view) => ReferenceEquals(view, _view) && view.Viewer.IsValid
        && view.Outcome is null && view.PendingDecisions.Count == 0;

    private bool TryCompose(PlayerView view, IEnumerable<LegalAction> choices, out DeclareBlockersAction? declaration)
    {
        declaration = null;
        if (!IsCurrent(view)) return false;
        var assignments = new List<BlockAssignment>();
        var used = new HashSet<CardInstanceId>();
        foreach (var choice in choices)
        {
            if (view.LegalActions.Count(current => ReferenceEquals(current, choice)) != 1
                || choice?.Action is not DeclareBlockersAction { Assignments.Count: > 0 } block || block.Player != view.Viewer) return false;
            foreach (var assignment in block.Assignments)
            {
                if (!assignment.Blocker.IsValid || !assignment.Attacker.IsValid || assignment.Blocker == assignment.Attacker
                    || !used.Add(assignment.Blocker)) return false;
                assignments.Add(assignment);
            }
        }
        if (assignments.Count == 0) return false;
        // This is intent only. The server must validate the entire declaration again at submission.
        declaration = new DeclareBlockersAction { Player = view.Viewer, Assignments = assignments.ToArray() };
        return true;
    }
}
