// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private const int DecisionPageSize = 40;
    private int _decisionPage;
    private Label _decisionSelectionSummary = null!;
    private Label _decisionSelectionProgress = null!;
    private readonly List<(Button Button, DecisionView Decision, DecisionOption Option)> _decisionLabelButtons = new();
    private readonly List<(Button Button, DecisionView Decision, int Position)> _libraryNavigationButtons = new();
    private Label? _privateLibraryHeading;
    private string _libraryHeadingKey = "match.decision.private_library";

    private void AddPrivateLibraryInspection(DecisionView decision)
    {
        _privateLibraryHeading = null;
        if (_view is not { } snapshot || decision.Kind != DecisionKind.ChooseCard
            || decision.MinSelections != 0 || decision.MaxSelections is < 0 or > 1) return;
        // InspectableCards is already the server's private disclosure, not an answer offer.
        var cards = snapshot.InspectableCards.Where(card => card.Zone.Kind == ZoneKind.Library
            && card.Zone.Owner == snapshot.Viewer).ToArray();
        if (cards.Length == 0 || cards.Select(card => card.Id).Distinct().Count() != cards.Length) return;
        var publiclyRevealed = cards.All(card => snapshot.Zones.Where(zone => zone.Zone == card.Zone)
            .SelectMany(zone => zone.Cards).Any(reference => reference.Id == card.Id && reference.Revealed));
        _libraryHeadingKey = publiclyRevealed ? "match.decision.public_library" : "match.decision.private_library";
        _privateLibraryHeading = MatchStyle.Label(UiLocalization.Text(_libraryHeadingKey), 14, MatchStyle.Muted);
        _privateLibraryHeading.Name = "PrivateLibraryInspectionHeading";
        _privateLibraryHeading.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _actions.AddChild(_privateLibraryHeading);
        foreach (var card in cards)
        {
            var button = MatchStyle.Button(card.Name);
            button.Name = "PrivateLibraryInspection_" + card.Id.Value;
            button.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
            button.TooltipText = card.Name;
            Fit(button); button.Disabled = _sending;
            void Show()
            {
                if (!CanUseInteractionButton(button) || !ReferenceEquals(snapshot, _view)
                    || !ReferenceEquals(decision, _view.PendingDecisions.FirstOrDefault())
                    || !_view.InspectableCards.Any(current => current == card)) return;
                PreviewInspection(card.Id);
            }
            button.MouseEntered += Show;
            button.FocusEntered += Show;
            button.Pressed += Show;
            _actions.AddChild(button);
        }
    }

    private void AddLibraryDecisionNavigation(DecisionView decision)
    {
        if (!DecisionLabels.IsLibraryPick(decision)) return;
        var row = new HBoxContainer { Name = "DecisionCardNavigation" };
        var groups = decision.Options.GroupBy(option => option.Card!.Value).ToArray();
        for (var index = 0; index < groups.Length; index++)
        {
            var position = index + 1; var option = groups[index].First(); var card = option.Card!.Value;
            var button = MatchStyle.Button(UiLocalization.Text("match.decision.card_orders", position));
            button.Name = "DecisionCard" + position; Fit(button); button.Disabled = _sending;
            _libraryNavigationButtons.Add((button, decision, position));
            button.MouseEntered += () => PreviewDecisionOption(decision, option);
            button.FocusEntered += () => PreviewDecisionOption(decision, option);
            button.Pressed += () => {
                if (GameplayBlocked || _sending || !ReferenceEquals(decision, _view?.PendingDecisions.FirstOrDefault())) return;
                ChooseCard(card);
            };
            row.AddChild(button);
        }
        _actions.AddChild(row);
    }

    private IReadOnlyList<DecisionOption> LibraryDecisionMenu(DecisionView decision)
    {
        if (_cardFilter is not { } card || !DecisionLabels.IsLibraryPick(decision)) return decision.Options;
        var filtered = decision.Options.Where(option => option.Card == card).ToArray();
        return filtered.Length > 0 ? filtered : decision.Options;
    }

    private void AddLibraryDecisionReturn(DecisionView decision, IReadOnlyList<DecisionOption> menu)
    {
        if (menu.Count == decision.Options.Count) return;
        var button = MatchStyle.Button("match.decision.show_all"); button.Name = "DecisionShowAll";
        Fit(button); button.Disabled = _sending;
        button.Pressed += () => {
            if (GameplayBlocked || _sending || !ReferenceEquals(decision, _view?.PendingDecisions.FirstOrDefault())) return;
            // This is navigation only: retain exact unanswered intent, not a new answer or card choice.
            _cardFilter = null; _decisionPage = 0; BuildActions();
        };
        _actions.AddChild(button);
    }

    private void RefreshDecisionLanguage()
    {
        RefreshInspectionLanguage();
        var decision = _view?.PendingDecisions.FirstOrDefault();
        if (decision is null || _presence?.WaitingForReconnect == true) return;
        if (decision.Kind == DecisionKind.ChooseBlockerPiles) { RefreshBlockerPileLanguage(); return; }
        if (_privateLibraryHeading is { } heading && IsInstanceValid(heading) && heading.IsInsideTree() && !heading.IsQueuedForDeletion())
            heading.Text = UiLocalization.Text(_libraryHeadingKey);
        GetNode<Label>("Rail/Content/Hint").Text = QuestionText(decision);
        foreach (var (button, original, position) in _libraryNavigationButtons)
        {
            if (!ReferenceEquals(original, decision) || !IsInstanceValid(button) || !button.IsInsideTree() || button.IsQueuedForDeletion()) continue;
            button.Text = UiLocalization.Text("match.decision.card_orders", position);
        }
        foreach (var (button, original, option) in _decisionLabelButtons)
        {
            if (!ReferenceEquals(original, decision) || !IsInstanceValid(button) || !button.IsInsideTree() || button.IsQueuedForDeletion()) continue;
            button.Text = DecisionOptionButtonText(decision, option);
            button.TooltipText = decision.RequiresOrdering ? button.Text : DecisionLabels.Option(decision, option, UiLocalization.Text);
        }
        RefreshDecisionSelectionSummary();
    }

    private void PreviewDecisionOption(DecisionView decision, DecisionOption option)
    {
        if (GameplayBlocked || _sending || !ReferenceEquals(decision, _view?.PendingDecisions.FirstOrDefault())
            || !option.Enabled || option.Card is not { } id) return;
        PreviewInspection(id);
    }

    private void RefreshDecisionSelectionSummary()
    {
        if (_decisionSelectionSummary is null || !IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion()) return;
        var decision = _view?.Outcome is null ? _view?.PendingDecisions.FirstOrDefault() : null;
        var labels = decision?.Options.Where(option => option.Enabled && _selectedOptions.Contains(option.Id))
            .Select(option => DecisionLabels.Option(decision!, option, UiLocalization.Text)).ToArray() ?? Array.Empty<string>();
        if (decision?.RequiresOrdering == true)
            labels = _selectedOptions.Select((id, index) => {
                var matches = decision.Options.Where(option => option.Id == id).Take(2).ToArray();
                return matches is [{ Enabled: true } option]
                    ? UiLocalization.Text("match.decision.order_item", index + 1, DecisionLabels.Option(decision, option, UiLocalization.Text)) : null;
            }).OfType<string>().ToArray();
        // Only the received selected options are rendered, in the same order as the outgoing answer.
        var text = labels.Length == 0 ? string.Empty : UiLocalization.Text(
            decision?.RequiresOrdering == true ? "match.decision.ordered" : "match.decision.selected", string.Join(" · ", labels));
        _decisionSelectionSummary.Text = text;
        _decisionSelectionSummary.TooltipText = text;
        _decisionSelectionSummary.Visible = labels.Length > 0;
        RefreshDecisionSelectionProgress(decision);
    }

    private void RefreshDecisionSelectionProgress(DecisionView? decision)
    {
        if (_decisionSelectionProgress is null) return;
        var text = decision is null || _presence?.WaitingForReconnect == true ? string.Empty : DecisionProgressText(decision);
        _decisionSelectionProgress.Text = text;
        _decisionSelectionProgress.TooltipText = text;
        _decisionSelectionProgress.Visible = text.Length > 0;
        if (text.Length > 0) _primary.Text = UiLocalization.Text(decision is null ? "match.decision.confirm" : DecisionPrimaryKey(decision));
    }

    private bool OneClickAnswer(DecisionView decision) => _tableMode && (ActionSelection.AnswersAtOnce(decision) || ZoneAnswer(decision) || TargetAnswer(decision));

    /// <summary>A question whose every option is a zone of a duel table: one click on a lit zone is the whole answer.</summary>
    private bool ZoneAnswer(DecisionView decision) =>
        false;

    /// <summary>One target to choose among cards on the duel table (an attack target): the click on the card is the whole answer.</summary>
    private bool TargetAnswer(DecisionView decision) =>
        false;

    /// <summary>What the main button says to a question: a game's own words, the hint of a one-click question, or "confirm".</summary>
    private string DecisionPrimaryKey(DecisionView decision) =>
        VCardDecisionPrimaryKey(decision) ??
        (OneClickAnswer(decision) && _selectedOptions.Count == 0 ? (ZoneAnswer(decision) ? "match.decision.zone" : TargetAnswer(decision) ? "match.decision.target" : "match.decision.yes_no") : "match.decision.confirm");

    private string DecisionProgressText(DecisionView decision)
    {
        // One click answers a plain yes or no, so there is nothing to count and nothing to confirm.
        if (decision.Kind == DecisionKind.ChooseBlockerPiles || OneClickAnswer(decision)) return string.Empty;
        if (_sending) return UiLocalization.Text("match.decision.progress.sent");
        var count = _selectedOptions.Count;
        if (decision.MinSelections < 0 || decision.MaxSelections < decision.MinSelections || count > decision.MaxSelections
            || _selectedOptions.Distinct(StringComparer.Ordinal).Count() != count
            || _selectedOptions.Any(id => decision.Options.Where(option => option.Id == id).Take(2).ToArray() is not [{ Enabled: true }]))
            return UiLocalization.Text("match.decision.progress.invalid");
        var ready = ActionSelection.CanConfirm(decision, _selectedOptions);
        if (decision.RequiresOrdering)
        {
            var total = decision.Options.Count;
            if (total < decision.MinSelections || total > decision.MaxSelections
                || decision.Options.Any(option => !option.Enabled)
                || decision.Options.Select(option => option.Id).Distinct(StringComparer.Ordinal).Count() != total)
                return UiLocalization.Text("match.decision.progress.invalid");
            return ready ? UiLocalization.Text("match.decision.progress.order_ready", count, total)
                : UiLocalization.Text("match.decision.progress.order_more", count, total, total - count);
        }
        if (decision.MinSelections == decision.MaxSelections)
            return ready ? UiLocalization.Text("match.decision.progress.exact_ready", count, decision.MaxSelections)
                : UiLocalization.Text("match.decision.progress.exact_more", count, decision.MaxSelections, decision.MinSelections - count);
        return ready ? UiLocalization.Text("match.decision.progress.range_ready", count, decision.MinSelections, decision.MaxSelections)
            : UiLocalization.Text("match.decision.progress.range_more", count, decision.MinSelections - count, decision.MaxSelections - count);
    }

    private string DecisionOptionButtonText(DecisionView decision, DecisionOption option)
    {
        var label = DecisionLabels.Option(decision, option, UiLocalization.Text);
        var index = _selectedOptions.IndexOf(option.Id);
        return index < 0 ? label : decision.RequiresOrdering
            ? UiLocalization.Text("match.decision.order_item", index + 1, label) : "✓ " + label;
    }

    private void AddDecisionPager(DecisionView decision)
    {
        var lastPage = Math.Max(0, (decision.Options.Count - 1) / DecisionPageSize);
        _decisionPage = Math.Clamp(_decisionPage, 0, lastPage);
        if (lastPage == 0) return;
        var row = new HBoxContainer { Name = "DecisionPager" };
        var previous = MatchStyle.Button("match.decision.previous"); previous.Name = "DecisionPreviousPage";
        var next = MatchStyle.Button("match.decision.next"); next.Name = "DecisionNextPage";
        previous.Disabled = _sending || _decisionPage == 0;
        next.Disabled = _sending || _decisionPage == lastPage;
        previous.Pressed += () => {
            if (CanUseInteractionButton(previous) && !previous.Disabled) ChangeDecisionPage(decision, -1);
        };
        next.Pressed += () => {
            if (CanUseInteractionButton(next) && !next.Disabled) ChangeDecisionPage(decision, 1);
        };
        row.AddChild(previous);
        row.AddChild(MatchStyle.Label(FormattableString.Invariant($"{_decisionPage + 1}/{lastPage + 1}"), 14, MatchStyle.Muted));
        row.AddChild(next);
        _actions.AddChild(row);
    }

    private void ChangeDecisionPage(DecisionView decision, int delta)
    {
        if (GameplayBlocked || _sending || !ReferenceEquals(decision, _view?.PendingDecisions.FirstOrDefault())) return;
        var lastPage = Math.Max(0, (decision.Options.Count - 1) / DecisionPageSize);
        _decisionPage = Math.Clamp(_decisionPage + delta, 0, lastPage);
        BuildActions();
    }
}
