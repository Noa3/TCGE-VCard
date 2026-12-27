// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A VCard response window in the opponent's turn (the Queue, 4.6.3-4.6.5), as the table shows it: the prompt says
/// that it is the player's moment to answer and which cards can, the answering Reinforcements are lit in the hand
/// (they are the only cards with offers), and the main button passes. The seat that waits reads that the other seat
/// is answering.
/// </summary>
/// <remarks>
/// Read from each view alone (<see cref="VCardResponseWindow"/>): a reconnect or a late view shows the same window
/// again, and nothing here sends anything on its own - <see cref="VCardPhaseAutomation"/> never answers a window.
/// </remarks>
public partial class MatchScreen
{
    /// <summary>The response window the viewer holds now at a VCard table, for checks; null when none.</summary>
    public VCardResponseWindow? VCardResponse => _view is { } view && VCardStageTable ? VCardResponseWindow.Read(view, _artworkGameId) : null;

    /// <summary>
    /// The table mode's prompt and main button in a response window, or while the other seat answers. True when it wrote
    /// them; the card's own buttons keep their hint once a card is clicked.
    /// </summary>
    private bool RefreshVCardResponseCaptions(PlayerView view, Label hint, LegalAction? fallback)
    {
        if (!VCardStageTable) return false;
        if (VCardResponseWindow.Read(view, _artworkGameId) is { } window)
        {
            _primary.Text = UiLocalization.Text("match.vcard.response.pass");
            _primary.TooltipText = PlainCaption(ActionButtonLabel(window.Pass));
            _primary.Disabled = _sending || !ReferenceEquals(fallback, window.Pass);
            if (!_actionRailHintActive) return true;
            if (_cardFilter is { } source && RingOwns(source))
                // A clicked Reinforcement speaks like any card with round buttons ("click again to play").
                hint.Text = UiLocalization.Text(RingHint,
                    _known.TryGetValue(source, out var card) ? card.Name : UiLocalization.Text("match.action.unknown_source"));
            else if (!_cardFilter.HasValue) hint.Text = ResponseHint(window);
            return true;
        }
        if (fallback is null && view.PendingDecisions.Count == 0 && string.Equals(view.Phase, "Setup", StringComparison.Ordinal)
            && view.Players.FirstOrDefault(player => player.Id != view.Viewer && player.Id == view.PriorityPlayer) is { } settingUp)
        {
            // The other seat answers its Board Setup questions (6.1.1.5): say who, instead of a bare "waiting".
            _primary.Text = UiLocalization.Text("match.table.primary.wait"); _primary.Disabled = true;
            if (_actionRailHintActive) hint.Text = UiLocalization.Text("match.vcard.setup_waiting", settingUp.DisplayName);
            return true;
        }
        if (fallback is null && view.Players.FirstOrDefault(player => player.Id != view.Viewer
                && VCardResponseWindow.Answering(view, player.Id, _artworkGameId)) is { } answering)
        {
            _primary.Text = UiLocalization.Text("match.table.primary.wait"); _primary.Disabled = true;
            if (_actionRailHintActive) hint.Text = UiLocalization.Text("match.vcard.response.waiting", answering.DisplayName);
            return true;
        }
        return false;
    }

    /// <summary>
    /// The main button of a Board Setup question that may be answered with nothing ("or none to finish") while nothing is
    /// chosen: it finishes the setup, and says so. Null for every other question.
    /// </summary>
    private string? VCardDecisionPrimaryKey(DecisionView decision) =>
        !VCardStageTable ? null
        : _view is { Phase: "Setup" } && decision.MinSelections == 0 && _selectedOptions.Count == 0 ? "match.vcard.setup_done"
        // What the button does to the chosen cards, not only that something is confirmed. Choosing none is no discard.
        : VCardEffectPresentation.AsksForDiscard(decision.Prompt) && (decision.MinSelections > 0 || _selectedOptions.Count > 0)
            ? decision.MaxSelections == 1 ? "match.vcard.discard_one" : "match.vcard.discard_many"
        : null;

    /// <summary>
    /// Why a card has to be discarded: the effect that asks for it, in the player's language. The rules' question names only the
    /// card. Null for every other question, and when the name does not say which effect it is.
    /// </summary>
    private string? DiscardReason(DecisionView decision)
    {
        if (VCardEffectPresentation.DiscardAskedBy(decision.Prompt) is not { } name) return null;
        var printed = _known.Values.Where(card => card.Name == name && VCardCardText.IsEffect(card.OracleText))
            .Select(card => card.OracleText!).Distinct(StringComparer.Ordinal).Take(2).ToArray();
        return printed.Length == 1 ? UiLocalization.Text("match.vcard.question_effect", VCardCardText.Read(printed[0], CardTextLocale)) : null;
    }

    private static string ResponseHint(VCardResponseWindow window) =>
        UiLocalization.Text(window.CardNames.Count == 1 ? "match.vcard.response.hint_one" : "match.vcard.response.hint_many",
            string.Join(", ", window.CardNames));

    /// <summary>The classic rail's main button in a response window: "Pass" in the window's own words.</summary>
    private string? VCardResponsePrimaryKey(PlayerView view) =>
        VCardStageTable && VCardResponseWindow.Read(view, _artworkGameId) is not null ? "match.vcard.response.pass" : null;
}
