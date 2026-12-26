// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private BandingDamageSelection? _bandingDamage;
    private readonly List<(Label Label, SpinBox Input)> _bandingDamageRows = [];

    private void BuildBandingDamageControls()
    {
        if (!_presentation.PriorityTable || _view is not { } view || _pending is not { } offer
            || _sending || GameplayBlocked)
        { _bandingDamage = null; return; }
        if (_bandingDamage?.IsCurrent(view, offer) != true) _bandingDamage = BandingDamageSelection.FromOffer(view, offer);
        if (_bandingDamage is not { } selection) return;
        var root = new VBoxContainer { Name = "BandingDamageControls" };
        for (var index = 0; index < selection.Count; index++)
        {
            var slot = index;
            var (label, input) = AddCombatDamageAmount(root, "BandingDamageAmount" + index, selection.Total, selection.Amount(index));
            _bandingDamageRows.Add((label, input));
            input.ValueChanged += amount =>
            {
                if (!CanEditCombatDamageAmount(input) || !ReferenceEquals(_bandingDamage, selection)
                    || _view is not { } current || !selection.IsCurrent(current, _pending)) return;
                selection.SetAmount(slot, (int)amount);
                RefreshBandingDamageSummary(selection);
            };
        }
        _actions.AddChild(root);
        _actions.MoveChild(root, 0);
        RefreshBandingDamageLanguage();
    }

    private void RefreshBandingDamageLanguage()
    {
        if (_bandingDamageRows.Count == 0 || _bandingDamage is not { } selection
            || _view is not { } view || !selection.IsCurrent(view, _pending)) return;
        for (var index = 0; index < _bandingDamageRows.Count; index++)
        {
            var (label, input) = _bandingDamageRows[index];
            if (!IsInstanceValid(input) || !input.IsInsideTree() || input.IsQueuedForDeletion()) continue;
            LocalizeCombatDamageAmount(label, input, selection.Recipient(index, UiLocalization.Text));
        }
        RefreshBandingDamageSummary(selection);
    }

    private void RefreshBandingDamageSummary(BandingDamageSelection selection)
    {
        var assigned = selection.Assigned;
        _actionRailHintActive = false;
        GetNode<Label>("Rail/Content/Hint").Text = UiLocalization.Text("match.banding_damage.summary",
            selection.Source(UiLocalization.Text), assigned, selection.Total);
        _primary.Text = UiLocalization.Text("match.banding_damage.confirm");
        _primary.Disabled = _sending || assigned != selection.Total;
    }

    private bool ConfirmBandingDamage()
    {
        if (_bandingDamage is not { } selection) return false;
        if (_view is { } view && selection.TryBuild(view, _pending, out var command))
        {
            _sending = true; _sendingAge = 0;
            LastSubmittedLabel = UiLocalization.Text("match.banding_damage.confirm");
            _bandingDamage = null; _pending = null;
            _send?.Invoke(command!); BuildActions();
        }
        // Do not send the preset or fall back to another action when an edited intent is stale or incomplete.
        return true;
    }

    private static (Label Label, SpinBox Input) AddCombatDamageAmount(VBoxContainer root, string name, int total, int amount)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var input = new SpinBox { Name = name, MinValue = 0, MaxValue = total, Step = 1, Value = amount, UpdateOnTextChanged = true };
        root.AddChild(label); root.AddChild(input);
        return (label, input);
    }

    private static void LocalizeCombatDamageAmount(Label label, SpinBox input, string recipient)
    {
        label.Text = UiLocalization.Text("match.banding_damage.recipient", recipient);
        input.TooltipText = label.Text;
        input.GetLineEdit().TooltipText = label.Text;
    }

    private bool CanEditCombatDamageAmount(SpinBox input) => IsInstanceValid(input) && input.IsInsideTree()
        && !input.IsQueuedForDeletion() && input.IsVisibleInTree() && IsVisibleInTree()
        && !GameplayBlocked && !_sending && !AltZoomActive && input.Editable;
}
