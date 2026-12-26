// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private DecisionRequest? _blockerPileRequest;
    private List<string>[] _blockerPiles = [];
    private int _blockerPileIndex;
    private int _blockerPilePage;
    private const int BlockerPilePageSize = 16;
    private readonly List<(Label Label, string Key, object[] Args)> _blockerPileLabels = new();
    private readonly List<(Button Button, string Key)> _blockerPileButtons = new();

    // Preserve only the same private question, not a partial draft over a newly authorized set of creatures.
    private bool ApplyBlockerPileView(PlayerView? previous, PlayerView view)
    {
        if (_blockerPileRequest is { } request && previous is not null
            && previous.Viewer == view.Viewer && previous.ActivePlayer == view.ActivePlayer
            && previous.TurnNumber == view.TurnNumber && previous.PhaseStep == view.PhaseStep
            && view.Outcome is null && view.PendingDecisions is [{ Kind: DecisionKind.ChooseBlockerPiles } current]
            && request.Id == current.Id && request.Prompt == current.Prompt && !current.RequiresOrdering
            && request.MinSelections == current.MinSelections && request.MaxSelections == current.MaxSelections
            && request.Options.SequenceEqual(current.Options) && HasEnoughVisibleAttackers(view, current.MinSelections))
            return _sending;

        _blockerPileRequest = null;
        _blockerPiles = [];
        _blockerPileIndex = _blockerPilePage = 0;
        if (!_presentation.PriorityTable || view.Outcome is not null || !view.Viewer.IsValid
            || view.PendingDecisions is not [{ Kind: DecisionKind.ChooseBlockerPiles } decision] || !decision.Id.IsValid
            || decision.MinSelections <= 0 || !HasEnoughVisibleAttackers(view, decision.MinSelections)
            || decision.Options.Count == 0 || decision.Options[0].Amount != decision.MinSelections) return false;

        var offered = new DecisionRequest(decision.Id, view.Viewer, decision.Kind, decision.Prompt,
            decision.Options, decision.MinSelections, decision.MaxSelections) { RequiresOrdering = decision.RequiresOrdering };
        var empty = new DecisionAnswer(decision.Id, Enumerable.Repeat(BlockerPileChoice.EndPile, decision.MinSelections).ToArray());
        if (!BlockerPileChoice.TryRead(offered, empty, out _)) return false;
        _blockerPileRequest = offered;
        _blockerPiles = Enumerable.Range(0, decision.MinSelections).Select(_ => new List<string>()).ToArray();
        return false;
    }

    private static bool HasEnoughVisibleAttackers(PlayerView view, int count) => view.Zones
        .Where(zone => zone.Zone.Kind == ZoneKind.Battlefield).SelectMany(zone => zone.Cards)
        .Where(card => card.IsAttacking).Select(card => card.Id).Distinct().Take(count).Count() == count;

    private bool CanAddToBlockerPile(DecisionOption option) => _blockerPileRequest is { } request
        && (option.Group == BlockerPileChoice.AdditionalPiles || !_blockerPiles.Any(pile => pile.Contains(option.Id)))
        && _blockerPiles.LongLength + _blockerPiles.Sum(pile => (long)pile.Count) < request.MaxSelections;

    private void ToggleBlockerPileCreature(string id)
    {
        if (_blockerPileRequest is not { } request || request.Options.Skip(1).FirstOrDefault(option => option.Id == id) is not { } option) return;
        var pile = _blockerPiles[_blockerPileIndex];
        if (pile.Remove(id)) return;
        if (CanAddToBlockerPile(option)) pile.Add(id);
    }

    private void BuildBlockerPileControls(DecisionView decision)
    {
        _targets.Clear();
        if (_blockerPileRequest is not { } request) { RefreshBlockerPileLanguage(); return; }
        var view = _view;
        var root = new VBoxContainer { Name = "BlockerPileControls" };
        _actions.AddChild(root);
        var selected = _blockerPiles[_blockerPileIndex];
        AddLabel(root, "match.blocker_piles.pile", _blockerPileIndex + 1, _blockerPiles.Length, selected.Count);
        if (_blockerPiles.Length > 1)
        {
            var nav = new HBoxContainer(); root.AddChild(nav);
            AddNavigation(nav, "BlockerPilePrevious", "match.decision.previous", _blockerPileIndex == 0,
                () => { _blockerPileIndex--; _blockerPilePage = 0; });
            AddNavigation(nav, "BlockerPileNext", "match.decision.next", _blockerPileIndex == _blockerPiles.Length - 1,
                () => { _blockerPileIndex++; _blockerPilePage = 0; });
        }
        foreach (var option in request.Options.Skip(1))
            if (selected.Contains(option.Id) || CanAddToBlockerPile(option)) _targets.Add(option.Card!.Value);
        var lastPage = Math.Max(0, (request.Options.Count - 2) / BlockerPilePageSize);
        if (lastPage > 0)
        {
            var nav = new HBoxContainer(); root.AddChild(nav);
            AddNavigation(nav, "BlockerPilePreviousPage", "match.decision.previous", _blockerPilePage == 0, () => _blockerPilePage--);
            AddLabel(nav, "match.blocker_piles.page", _blockerPilePage + 1, lastPage + 1);
            AddNavigation(nav, "BlockerPileNextPage", "match.decision.next", _blockerPilePage == lastPage, () => _blockerPilePage++);
        }
        foreach (var option in request.Options.Skip(1 + _blockerPilePage * BlockerPilePageSize).Take(BlockerPilePageSize))
        {
            var id = option.Card!.Value;
            var inPile = selected.Contains(option.Id);
            var reusable = option.Group == BlockerPileChoice.AdditionalPiles;
            var button = MatchStyle.Button($"{(inPile ? "✓ " : "")}{option.Label} (#{id.Value}){(reusable ? " ↻" : "")}");
            button.Name = "BlockerPileCreature" + id.Value;
            button.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
            button.TooltipText = button.Text;
            Fit(button); button.Disabled = _sending || (!inPile && !CanAddToBlockerPile(option));
            button.MouseEntered += () => PreviewDecisionOption(decision, option);
            button.FocusEntered += () => PreviewDecisionOption(decision, option);
            button.Pressed += () => Edit(button, () => ToggleBlockerPileCreature(option.Id));
            root.AddChild(button);
        }
        RefreshBlockerPileLanguage();

        void Edit(Button button, Action edit)
        {
            if (!CanUseInteractionButton(button) || AltZoomActive || !ReferenceEquals(_view, view)
                || !ReferenceEquals(_blockerPileRequest, request)) return;
            var restoreFocus = button.HasFocus();
            var name = button.Name.ToString();
            edit(); BuildActions();
            if (restoreFocus)
            {
                var replacement = _actions.FindChild(name, true, false) as Button;
                if (replacement is { Disabled: false }) replacement.GrabFocus();
                else if (!_primary.Disabled) _primary.GrabFocus();
            }
        }
        void AddNavigation(Node parent, string name, string key, bool disabled, Action edit)
        {
            var button = MatchStyle.Button(UiLocalization.Text(key)); button.Name = name;
            Fit(button); button.Disabled = _sending || disabled;
            button.Pressed += () => Edit(button, edit);
            _blockerPileButtons.Add((button, key)); parent.AddChild(button);
        }
        void AddLabel(Node parent, string key, params object[] args)
        {
            var label = MatchStyle.Label(UiLocalization.Text(key, args), 14, MatchStyle.Muted);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _blockerPileLabels.Add((label, key, args)); parent.AddChild(label);
        }
    }

    private void RefreshBlockerPileLanguage()
    {
        foreach (var (label, key, args) in _blockerPileLabels) label.Text = UiLocalization.Text(key, args);
        foreach (var (button, key) in _blockerPileButtons) button.Text = UiLocalization.Text(key);
        GetNode<Label>("Rail/Content/Hint").Text = UiLocalization.Text(_sending ? "match.decision.progress.sent"
            : _blockerPileRequest is null ? "match.decision.progress.invalid" : "match.blocker_piles.hint");
        _primary.Text = UiLocalization.Text("match.blocker_piles.confirm");
        _primary.Disabled = _sending || _blockerPileRequest is null;
    }

    private void ConfirmBlockerPiles(DecisionView decision)
    {
        if (_blockerPileRequest is not { } request || request.Id != decision.Id || _answer is not { } send) return;
        var selected = _blockerPiles.SelectMany(pile => pile.Append(BlockerPileChoice.EndPile)).ToArray();
        if (!BlockerPileChoice.TryRead(request, new DecisionAnswer(decision.Id, selected), out _)) return;
        BeginDecisionSubmission(decision.Id);
        send(decision.Id, selected);
    }
}
