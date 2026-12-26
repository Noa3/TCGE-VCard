// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private StackDisplay? _stackTargets;

    private void RefreshStackTargetChoices()
    {
        if (_stackTargets is null || _view is null) return;
        var choices = new HashSet<StackItemId>();
        if (!GameplayBlocked && !_sending && _pending is { } pending)
            foreach (var id in _view.Stack.Select(row => row.Id).Distinct())
                if (ActionSelection.ForStackTarget(_view, pending, id) is not null) choices.Add(id);
        StackItemId? selected = _pending?.Action switch
        {
            PlayCardAction { StackTargets.Count: 1 } play => play.StackTargets[0],
            ActivateAbilityAction { StackTargets.Count: 1 } ability => ability.StackTargets[0],
            _ => null,
        };
        _stackTargets.SetTargetChoices(choices, selected);
    }

    private void ChooseStackTarget(StackItemId id)
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree()) return;
        if (GameplayBlocked || _sending || _view is null || _pending is null) return;
        if (ActionSelection.ForStackTarget(_view, _pending, id) is { } offered) SelectAction(offered);
    }
}
