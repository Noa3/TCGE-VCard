// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private CombatDamageBatchSelection? _jointDamage;
    private readonly List<(Label Label, CombatDamageBatchSelection.SourceAllocation Source)> _jointDamageHeadings = [];
    private readonly List<(Label Label, SpinBox Input, CombatDamageBatchSelection.SourceAllocation Source, int Slot)> _jointDamageRows = [];

    private void BuildJointDamageControls()
    {
        if (_view is not { } view || _pending is not { Action: AssignCombatDamageBatchAction } offer)
        { _jointDamage = null; return; }
        _primary.Disabled = true;
        if (!_presentation.PriorityTable || _sending || GameplayBlocked)
        { _jointDamage = null; return; }
        if (_jointDamage?.IsCurrent(view, offer) != true) _jointDamage = CombatDamageBatchSelection.FromOffer(view, offer);
        if (_jointDamage is not { } plan) return;

        var root = new VBoxContainer { Name = "CombatDamageBatchControls" };
        for (var i = 0; i < plan.Sources.Count; i++)
        {
            var source = plan.Sources[i];
            var heading = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            heading.AddThemeColorOverride("font_color", MatchStyle.Gold);
            _jointDamageHeadings.Add((heading, source));
            root.AddChild(heading);
            for (var index = 0; index < source.Count; index++)
            {
                var slot = index;
                var (label, input) = AddCombatDamageAmount(root, $"CombatDamageBatchAmount{i}_{index}", source.Total, source.Amount(index));
                _jointDamageRows.Add((label, input, source, slot));
                input.ValueChanged += amount =>
                {
                    if (!CanEditCombatDamageAmount(input) || !ReferenceEquals(_jointDamage, plan)
                        || _view is not { } current || !plan.IsCurrent(current, _pending)) return;
                    source.SetAmount(slot, (int)amount);
                    heading.Text = JointDamageHeading(current, source);
                    _primary.Disabled = !plan.Complete;
                };
            }
        }
        _actions.AddChild(root);
        _actions.MoveChild(root, 0);
        RefreshJointDamageLanguage();
    }

    private void RefreshJointDamageLanguage()
    {
        if (_jointDamageRows.Count == 0 || _jointDamage is not { } plan || _view is not { } view || !plan.IsCurrent(view, _pending)) return;
        foreach (var (heading, source) in _jointDamageHeadings)
            if (IsInstanceValid(heading) && heading.IsInsideTree()) heading.Text = JointDamageHeading(view, source);
        foreach (var (label, input, source, slot) in _jointDamageRows)
            if (IsInstanceValid(input) && input.IsInsideTree() && !input.IsQueuedForDeletion())
                LocalizeCombatDamageAmount(label, input, source.Recipient(view, slot, UiLocalization.Text));
        _actionRailHintActive = false;
        GetNode<Label>("Rail/Content/Hint").Text = UiLocalization.Text("match.combat_damage_batch.prompt");
        _primary.Text = UiLocalization.Text("match.combat_damage_batch.confirm");
        _primary.Disabled = _sending || !plan.Complete;
    }

    private static string JointDamageHeading(PlayerView view, CombatDamageBatchSelection.SourceAllocation source) =>
        UiLocalization.Text("match.combat_damage_batch.source", BandingDamageSelection.CreatureLabel(view, source.Source, UiLocalization.Text), source.Assigned, source.Total);

    private bool ConfirmJointDamage()
    {
        if (_pending?.Action is not AssignCombatDamageBatchAction) return false;
        if (_view is { } view && _jointDamage is { } plan && plan.TryBuild(view, _pending, out var command))
        {
            _sending = true; _sendingAge = 0;
            LastSubmittedLabel = UiLocalization.Text("match.combat_damage_batch.confirm");
            _jointDamage = null; _pending = null;
            // Disable the old controls before dispatch: a local rejection can arrive at once.
            BuildActions();
            _send?.Invoke(command!);
        }
        // Incomplete and stale plans must not fall through to the template action.
        return true;
    }
}
