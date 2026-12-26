// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private int? _battlefieldTargetSlot;
    private CardInstanceId? _battlefieldTargetSource;

    private bool CanSelectPairedBattlefieldTargets =>
        !GameplayBlocked && !_sending && _view is { Outcome: null, PendingDecisions.Count: 0 }
        && _pending?.Action is PlayCardAction { Targets.Count: 2, StackTargets.Count: 0, PlayerTargets.Count: 0 } play
        && _view.LegalActions.Any(offer => ReferenceEquals(offer, _pending))
        && ActionSelection.ForBattlefieldSpellTarget(_view, _pending, play.Targets[0], 0) is not null;

    public void ChooseFirstBattlefieldTarget() => ChooseBattlefieldTargetSlot(0,
        GetNode<Button>("Rail/Content/PairedTargetSlots/First"));

    public void ChooseSecondBattlefieldTarget() => ChooseBattlefieldTargetSlot(1,
        GetNode<Button>("Rail/Content/PairedTargetSlots/Second"));

    private void ChooseBattlefieldTargetSlot(int slot, Button button)
    {
        if (!CanUseInteractionButton(button) || !CanSelectPairedBattlefieldTargets) return;
        _battlefieldTargetSlot = slot;
        RefreshBattlefieldTargetSlots();
    }

    private LegalAction? SelectedBattlefieldSpellTarget(PlayerView view, LegalAction pending, CardInstanceId target)
    {
        if (_battlefieldTargetSlot is not (0 or 1) || pending.Action is not PlayCardAction { Targets.Count: 2 } play)
            return ActionSelection.ForBattlefieldSpellTarget(view, pending, target);
        var slot = _battlefieldTargetSlot.Value;
        var selected = ActionSelection.ForBattlefieldSpellTarget(view, pending, target, slot);
        if (selected is not null) return selected;
        // With two creatures, the other occupied slot cannot be preserved. Only an explicitly
        // received reciprocal pair may swap them; never guess a different recipient or send here.
        return target == play.Targets[1 - slot] ? ActionSelection.ForSwappedBattlefieldSpellTargets(view, pending) : null;
    }

    private void RefreshBattlefieldTargetSlots()
    {
        var choices = GetNode<HBoxContainer>("Rail/Content/PairedTargetSlots");
        var first = choices.GetNode<Button>("First");
        var second = choices.GetNode<Button>("Second");
        var available = CanSelectPairedBattlefieldTargets;
        var source = available && _pending?.Action is PlayCardAction play ? play.Card : (CardInstanceId?)null;
        if (!available || source != _battlefieldTargetSource) _battlefieldTargetSlot = null;
        _battlefieldTargetSource = source;
        choices.Visible = available;
        first.Disabled = second.Disabled = !available;
        first.ButtonPressed = available && _battlefieldTargetSlot == 0;
        second.ButtonPressed = available && _battlefieldTargetSlot == 1;
        first.Text = UiLocalization.Text("match.target.first");
        second.Text = UiLocalization.Text("match.target.second");
    }
}
