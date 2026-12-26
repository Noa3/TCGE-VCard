// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private AttackBandPlan? _attackBandPlan;
    private readonly List<(Button Button, string Key, object[] Args)> _attackBandButtons = [];

    private void BuildAttackBandControls()
    {
        if (!_presentation.PriorityTable || _view is not { } view || _pending is not { } offer)
        { _attackBandPlan = null; return; }
        if (_attackBandPlan?.IsCurrent(view, offer) != true) _attackBandPlan = AttackBandPlan.FromOffer(view, offer);
        if (_attackBandPlan is not { } plan) return;

        var root = new VBoxContainer { Name = "AttackBandControls" };
        _actions.AddChild(root);
        _actions.MoveChild(root, 0);
        for (var group = 0; group < plan.GroupCount; group++)
        {
            var index = group;
            var button = Add("AttackBandGroup" + index, "match.attack_band.group", () => plan.SelectGroup(index), true,
                index + 1, plan.GroupSize(index));
            button.ToggleMode = true;
            button.SetPressedNoSignal(index == plan.ActiveGroup);
        }
        if (plan.GroupCount > 0)
        {
            Add("AttackBandNew", "match.attack_band.new", plan.StartAnother, plan.CanStartAnother);
            Add("AttackBandClear", "match.attack_band.clear", () => { plan.Clear(); return true; }, true);
        }
        foreach (var id in plan.Attackers)
        {
            // A separate row per instance also distinguishes multiple copies with the same name.
            var name = _known.TryGetValue(id, out var card) ? $"{card.Name} · #{id.Value}" : $"#{id.Value}";
            var membership = plan.Membership(id);
            var member = "AttackBandMember" + id.Value;
            if (membership is { } group)
                Add(member, group == plan.ActiveGroup ? "match.attack_band.remove" : "match.attack_band.member",
                    () => plan.Toggle(id), plan.CanToggle(id), group + 1, name);
            else
                Add(member, plan.ActiveGroup.HasValue ? "match.attack_band.add" : "match.attack_band.start_with",
                    () => plan.Toggle(id), plan.CanToggle(id), name);
        }
        RefreshAttackBandLanguage();

        Button Add(string name, string key, Func<bool> edit, bool enabled, params object[] args)
        {
            var button = MatchStyle.Button(UiLocalization.Text(key, args));
            button.Name = name; Fit(button); button.Disabled = _sending || !enabled;
            _attackBandButtons.Add((button, key, args));
            root.AddChild(button);
            button.Pressed += () =>
            {
                if (!CanUseInteractionButton(button) || !ReferenceEquals(_attackBandPlan, plan) || _view is not { } current
                    || !plan.IsCurrent(current, _pending) || !edit()) return;
                var hadFocus = button.HasFocus();
                BuildActions();
                if (hadFocus)
                {
                    var next = _attackBandButtons.FirstOrDefault(entry => entry.Button.Name == name && !entry.Button.Disabled).Button;
                    if (next is not null) next.GrabFocus(); else FocusInteraction();
                }
            };
            return button;
        }
    }

    private void RefreshAttackBandLanguage()
    {
        if (_attackBandButtons.Count == 0 || _attackBandPlan is not { } plan || _view is not { } view
            || !plan.IsCurrent(view, _pending)) return;
        foreach (var (button, key, args) in _attackBandButtons)
            if (IsInstanceValid(button) && button.IsInsideTree() && !button.IsQueuedForDeletion())
            { button.Text = UiLocalization.Text(key, args); button.TooltipText = button.Text; }

        _actionRailHintActive = false;
        var defender = view.Players.FirstOrDefault(player => player.Id == plan.Defender)?.DisplayName ?? plan.Defender.ToString();
        GetNode<Label>("Rail/Content/Hint").Text = plan.ActiveGroup.HasValue
            ? UiLocalization.Text("match.attack_band.edit", plan.GroupCount, defender)
            : UiLocalization.Text("match.attack_band.start", defender);
        if (plan.GroupCount > 0) _primary.Text = UiLocalization.Text("match.attack_band.confirm");
    }

    private bool ConfirmAttackBandPlan()
    {
        if (_attackBandPlan is not { GroupCount: > 0 } plan) return false;
        if (_view is { } view && plan.TryBuild(view, _pending, out var declaration))
        {
            _sending = true; _sendingAge = 0;
            LastSubmittedLabel = UiLocalization.Text("match.attack_band.confirm");
            _attackBandPlan = null; _pending = null;
            _send?.Invoke(declaration!); BuildActions();
        }
        // Never silently fall back to an ordinary attack when a grouped intent was selected.
        return true;
    }
}
