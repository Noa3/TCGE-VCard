// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private BlockDeclarationPlan? _blockPlan;
    private int _blockPlanPage;
    private readonly List<(Button Button, string Key, object[] Args)> _blockPlanButtons = new();
    private readonly List<(Label Label, BlockAssignment Assignment)> _blockPlanLabels = new();

    private void BuildBlockPlanControls()
    {
        if (!_presentation.PriorityTable) { _blockPlan = null; return; }
        if (_view is null || _view.Outcome is not null
            || _view.PendingDecisions.Count != 0
            || !_view.LegalActions.Any(offer => offer.Action is DeclareBlockersAction block && block.Player == _view.Viewer)) return;
        // Table mode drafts the same plan on the cards; only its summary and confirmation stay here.
        if (_tableMode) { RefreshBlockPlanLanguage(); return; }
        var root = new VBoxContainer { Name = "BlockPlanControls" }; _actions.AddChild(root);
        if (BlockDeclarationPlan.OptionsFor(_view) is not null)
        {
            if (_blockPlan is { Options: not null } custom)
                BuildCustomBlockPlan(_view, custom, Add);
            else
            {
                var view = _view;
                var edit = Add("BlockPlanEdit", "match.block_plan.edit");
                edit.Pressed += () =>
                {
                    if (!CanUseInteractionButton(edit) || !ReferenceEquals(_view, view)) return;
                    _blockPlan = new BlockDeclarationPlan(view); _blockPlanPage = 0;
                    _pending = null; _cardFilter = null; _page = 0; BuildActions();
                };
            }
            RefreshBlockPlanLanguage();
            return;
        }
        if (_pending is { Action: DeclareBlockersAction { Assignments.Count: > 0 } } selected)
        {
            var button = Add("BlockPlanAdd", "match.block_plan.add");
            button.Disabled = _sending || !(_blockPlan ?? new BlockDeclarationPlan(_view)).CanAdd(_view, selected);
            button.Pressed += () =>
            {
                if (!CanUseInteractionButton(button) || !ReferenceEquals(_pending, selected) || _view is null) return;
                var draft = _blockPlan ?? new BlockDeclarationPlan(_view);
                if (!draft.TryAdd(_view, selected)) return;
                _blockPlan = draft; _pending = null; _cardFilter = null; _page = 0; BuildActions();
            };
        }
        if (_blockPlan is { Choices.Count: > 0 } plan)
        {
            for (var index = 0; index < plan.Choices.Count; index++)
            {
                var choice = plan.Choices[index]; var button = Add("BlockPlanRemove" + index, "match.block_plan.remove", index + 1);
                button.Pressed += () =>
                {
                    if (!CanUseInteractionButton(button) || _view is null || !ReferenceEquals(_blockPlan, plan) || !plan.TryRemove(_view, choice)) return;
                    BuildActions();
                };
                foreach (var assignment in ((DeclareBlockersAction)choice.Action).Assignments)
                {
                    // Use public offered instance IDs, never private metadata or untrusted name fallbacks.
                    var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                    _blockPlanLabels.Add((label, assignment)); root.AddChild(label);
                }
            }
            var clear = Add("BlockPlanClear", "match.block_plan.clear");
            clear.Pressed += () =>
            {
                if (!CanUseInteractionButton(clear) || !ReferenceEquals(_blockPlan, plan)) return;
                _blockPlan = null; _pending = null; BuildActions();
            };
            if (plan.TryBuild(_view, out var declaration))
                foreach (var assignment in declaration!.Assignments) { _targets.Add(assignment.Blocker); _targets.Add(assignment.Attacker); }
        }
        RefreshBlockPlanLanguage();

        Button Add(string name, string key, params object[] args)
        {
            var button = MatchStyle.Button(UiLocalization.Text(key, args)); button.Name = name;
            Fit(button); button.Disabled = _sending; button.TooltipText = button.Text;
            _blockPlanButtons.Add((button, key, args)); root.AddChild(button); return button;
        }
    }

    private void BuildCustomBlockPlan(PlayerView view, BlockDeclarationPlan plan, Func<string, string, object[], Button> add)
    {
        for (var index = 0; index < plan.Assignments.Count; index++)
        {
            var pair = plan.Assignments[index];
            var remove = add("BlockPlanRemove" + index, "match.block_plan.remove_pair", PairNames(pair));
            remove.Pressed += () =>
            {
                if (CanEdit(remove) && plan.TryRemove(view, pair)) BuildActions();
            };
            _targets.Add(pair.Blocker); _targets.Add(pair.Attacker);
        }

        var available = plan.AvailablePairs(view).ToArray();
        const int pageSize = 16;
        var pages = (available.Length + pageSize - 1) / pageSize;
        _blockPlanPage = Math.Min(_blockPlanPage, Math.Max(0, pages - 1));
        foreach (var pair in available.Skip(_blockPlanPage * pageSize).Take(pageSize))
        {
            var button = add($"BlockPlanPair{pair.Blocker.Value}_{pair.Attacker.Value}", "match.block_plan.add_pair", PairNames(pair));
            button.Pressed += () =>
            {
                if (CanEdit(button) && plan.TryAdd(view, pair)) BuildActions();
            };
        }
        if (pages > 1)
        {
            var next = add("BlockPlanNextPage", "match.action.next_page", [_blockPlanPage + 1, pages]);
            next.Pressed += () =>
            {
                if (!CanEdit(next)) return;
                _blockPlanPage = (_blockPlanPage + 1) % pages; BuildActions();
            };
        }
        var clear = add("BlockPlanClear", "match.block_plan.clear", []);
        clear.Pressed += () => { if (CanEdit(clear)) Cancel(); };

        bool CanEdit(Button button) => CanUseInteractionButton(button)
            && ReferenceEquals(_view, view) && ReferenceEquals(_blockPlan, plan);
        object[] PairNames(BlockAssignment pair) => [Name(pair.Blocker), Name(pair.Attacker)];
        string Name(CardInstanceId id) => _known.TryGetValue(id, out var card) && !string.IsNullOrWhiteSpace(card.Name)
            ? $"{card.Name} (#{id.Value})" : $"#{id.Value}";
    }

    private void RefreshBlockPlanLanguage()
    {
        foreach (var (button, key, args) in _blockPlanButtons)
            if (IsInstanceValid(button) && button.IsInsideTree() && !button.IsQueuedForDeletion())
            { button.Text = UiLocalization.Text(key, args); button.TooltipText = button.Text; }
        foreach (var (label, assignment) in _blockPlanLabels)
            if (IsInstanceValid(label) && label.IsInsideTree() && !label.IsQueuedForDeletion())
                label.Text = UiLocalization.Text("match.block_plan.pair", assignment.Blocker.Value, assignment.Attacker.Value);
        if (_blockPlan is { Options: { } options } custom && _view is not null)
        {
            _actionRailHintActive = false;
            var ready = custom.TryBuild(_view, out _);
            GetNode<Label>("Rail/Content/Hint").Text = UiLocalization.Text(
                ready ? "match.block_plan.custom_ready" : "match.block_plan.custom_incomplete",
                custom.DraftScore, options.RequiredScore);
            _primary.Text = UiLocalization.Text("match.block_plan.confirm");
            _primary.Disabled = _sending || !ready;
            return;
        }
        if (_blockPlan is not { Choices.Count: > 0 } plan || _view is null) return;
        // Added choices take precedence over an unadded source selection, and the caption says so explicitly.
        _actionRailHintActive = false;
        GetNode<Label>("Rail/Content/Hint").Text = UiLocalization.Text("match.block_plan.summary", plan.AssignmentCount);
        _primary.Text = UiLocalization.Text("match.block_plan.confirm");
        _primary.Disabled = _sending || !plan.TryBuild(_view, out _);
    }

    private bool ConfirmBlockPlan()
    {
        if (_blockPlan is not { } plan || plan.Options is null && plan.Choices.Count == 0) return false;
        if (_view is not null && plan.TryBuild(_view, out var declaration))
        {
            _sending = true; _sendingAge = 0;
            LastSubmittedLabel = UiLocalization.Text("match.block_plan.summary", plan.AssignmentCount);
            // Sent intent must not be re-armed by a local request timeout without a new server view.
            _blockPlan = null; _pending = null;
            BuildActions(); _send?.Invoke(declaration!);
        }
        // Invalid or stale intent must not fall back to the last single assignment or a priority pass.
        return true;
    }
}
