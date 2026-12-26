// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private static readonly string[] PlayerSeatStyleStates = ["normal", "hover", "pressed", "disabled"];

    private static void FitPlayerSeatCaption(Button button)
    {
        var font = button.GetThemeFont("font");
        var size = button.GetThemeFontSize("font_size");
        var textHeight = button.Text.Split('\n').Sum(line => font.GetStringSize(line, fontSize: size).Y);
        var padding = PlayerSeatStyleStates.Max(state => button.GetThemeStylebox(state).GetMinimumSize().Y);
        var minimum = button.GetCombinedMinimumSize();
        button.Size = new Vector2(minimum.X, Math.Max(minimum.Y, textHeight + padding));
    }

    private static void ResetPlayerSeatAppearance(Button button, Color border)
    {
        foreach (var state in PlayerSeatStyleStates)
        {
            var box = (StyleBoxFlat)button.GetThemeStylebox(state);
            box.BorderColor = border;
            box.BgColor = state switch
            {
                "hover" => new Color(UiLook.Now.ButtonHover),
                "pressed" => new Color(UiLook.Now.ButtonPressed),
                "disabled" => new Color(UiLook.Now.ButtonDisabled),
                _ => new Color(UiLook.Now.Ink + "ef"),
            };
        }
    }

    private bool HasPendingPlayerTarget => _pending?.Action is
        PlayCardAction { PlayerTargets.Count: > 0 } or ActivateAbilityAction { PlayerTargets.Count: > 0 }
        || _pending?.Action is PlayCardAction { Targets.Count: 1, StackTargets.Count: 0 }
            && _view is not null && _view.Players.Any(player => ActionSelection.ForPlayerTarget(_view, _pending, player.Id) is not null);

    private void ChoosePlayerSeat(Button button, PlayerId player)
    {
        if (!CanUseInteractionButton(button)) return;
        if (_tableMode && _aim is not null) { ChooseAimPlayer(player); return; }
        if (HasPendingPlayerTarget)
        {
            if (ActionSelection.ForPlayerTarget(_view!, _pending!, player) is { } offered) SelectAction(offered);
            return;
        }
        FocusPlayer(player);
    }

    private void RefreshPlayerTargetChoices()
    {
        if (_view is not null && TableLayout.IsShared(_view)) BuildSeats(_view);
    }

    private void ApplyPlayerSeatChoice(Button button, PlayerView view, PlayerViewEntry player, string score)
    {
        if (GameplayBlocked || _sending) return;
        // Table mode asks for the player before any offer is selected; the seats it may be are marked like
        // the classic alternatives, so at a shared table a possible target looks like one too.
        if (_tableMode && _aim is { } aim && ReferenceEquals(aim.View, view))
        {
            if (!aim.Players.Contains(player.Id)) return;
            button.Text = UiLocalization.Text("match.player_target.choose", player.Id.Value, player.DisplayName, score);
            button.TooltipText = UiLocalization.Text("match.table.target.player", player.DisplayName);
            var candidate = new Color(UiLook.Now.Candidate);
            foreach (var state in PlayerSeatStyleStates)
                ((StyleBoxFlat)button.GetThemeStylebox(state)).BgColor = state switch
                {
                    "hover" => candidate.Lightened(.15f),
                    "pressed" => candidate.Lightened(.25f),
                    _ => candidate,
                };
            return;
        }
        if (_pending is null) return;
        var offer = ActionSelection.ForPlayerTarget(view, _pending, player.Id);
        if (offer is null) return;
        var selected = ReferenceEquals(offer, _pending);
        button.Text = UiLocalization.Text(selected ? "match.player_target.selected" : "match.player_target.choose",
            player.Id.Value, player.DisplayName, score);
        var role = PlayerHudPresentation.SeatRoleKey(view, player, _presentation);
        if (role is not null)
            button.Text = UiLocalization.Text("match.player_target.with_status", button.Text, UiLocalization.Text(role));
        button.TooltipText = UiLocalization.Text("match.player_target.with_status", button.Text,
            UiLocalization.Text("match.action.confirm_hint", ActionSelection.ButtonLabel(offer, view, UiLocalization.Text)));
        // Turn/priority own the border. Target choice has an independent fill and explicit caption.
        var fill = selected ? new Color(UiLook.Now.Chosen) : new Color(UiLook.Now.Candidate);
        foreach (var state in PlayerSeatStyleStates)
            ((StyleBoxFlat)button.GetThemeStylebox(state)).BgColor = state switch
            {
                "hover" => fill.Lightened(.15f),
                "pressed" => fill.Lightened(.25f),
                _ => fill,
            };
    }
}
