// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private bool _actionRailMenuActive, _actionRailHintActive;
    private int _actionRailMenuCount;
    private Button? _actionRailNextPage;

    private void RefreshActionRailLanguage()
    {
        _cancel.Text = UiLocalization.Text("match.action.reset");
        // Decisions, zone inspectors and reconnect policy own their separate captions.
        if (!_actionRailMenuActive || _view is null) return;
        var pass = _view.LegalActions.FirstOrDefault(offer => offer.Action is PassPriorityAction);
        _primary.Text = UiLocalization.Text(_view.Outcome is not null ? "match.table.primary.over"
            : _pending is not null ? "match.action.confirm"
            : pass is null ? "match.action.choose"
            // A game without priority has nothing to pass on its own turn: the button ends the Main Phase or moves on, in the words the
            // table mode's button already uses (MatchScreen.TableMode) - "Priorität abgeben" was another table's word here.
            : _artworkGameId == "vcard" ? (pass.Label == "End the Main Phase" ? "match.vcard.end_main_primary"
                : VCardResponsePrimaryKey(_view) ?? "match.table.primary.pass")
            // "Priority" is the word of the tables that have it; the others move on.
            : _presentation.PriorityTable ? "match.action.pass_priority" : "match.table.primary.pass");
        if (_view.Outcome is not null) _primary.Disabled = true;
        if (_actionRailNextPage is { } next && IsInstanceValid(next) && next.IsInsideTree() && !next.IsQueuedForDeletion())
            next.Text = UiLocalization.Text("match.action.next_page", _page + 1, 1 + (_actionRailMenuCount - 1) / 40);
        if (!_actionRailHintActive) return;
        string text;
        if (_pending is not null)
        {
            var noAttackLabel = ActionSelection.NoAttackLabel(_pending, _view, UiLocalization.Text, _artworkGameId);
            var label = noAttackLabel ?? ActionSelection.ButtonLabel(_pending, _view, UiLocalization.Text, _artworkGameId);
            if (noAttackLabel is null && _pending.Action is DeclareAttackersAction attack
                && _view.Players.FirstOrDefault(player => player.Id == attack.Defender) is { } defender)
                label = UiLocalization.Text("match.action.declared_defender", label, defender.DisplayName);
            text = UiLocalization.Text("match.action.confirm_hint", label);
        }
        else if (_cardFilter is { } source)
            text = UiLocalization.Text("match.action.source_actions",
                _known.TryGetValue(source, out var card) ? card.Name : UiLocalization.Text("match.action.unknown_source"), _actionRailMenuCount);
        else if (VCardResponse is { } window) text = ResponseHint(window); // a VCard response window says what can answer
        else text = UiLocalization.Text("match.action.available", _actionRailMenuCount);
        GetNode<Label>("Rail/Content/Hint").Text = text;
    }
}
