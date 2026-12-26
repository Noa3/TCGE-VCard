// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private bool UseStaticScoreBadges => _world.ReducedMotion || _world.Quality == 0;

    private void BuildDuelHud(VBoxContainer parent, PlayerViewEntry player, PlayerView view, bool baseline)
    {
        var hud = parent.GetChildren().OfType<DuelPlayerHud>().FirstOrDefault();
        if (hud is null)
        {
            Empty(parent);
            // A stage table builds its own seat badge from the start; every other table keeps the life crest.
            hud = new DuelPlayerHud { Name = $"PlayerHud_{player.Id.Value}", VCardSeat = _presentation == MatchPresentationProfile.VCard };
            parent.AddChild(hud);
            hud.ZonesRequested += ShowPublicZones;
            hud.TargetRequested += player =>
            {
                ChooseAimPlayer(player);
                // The crest stays visible as the chosen target; Space must confirm, not press it again.
                if (_tableMode && CanUseInteractionButton(_primary)) _primary.GrabFocus();
            };
        }
        hud.Name = $"PlayerHud_{player.Id.Value}";
        // The goal is read from the format record compiled into the client, as the duel layout reads the board
        // size from the format: the view's ScoreView carries no target, and a points goal is the format's
        // decision (2.1.0.1). A server running another module version could disagree - the same exposure the
        // duel columns have. The lobby's "(3 Punkte)" labels are catalogue text, pinned to PointsToWin by test.
        hud.PointsToWin = VCardPointsToWin;
        hud.TurnsPerRound = _presentation == MatchPresentationProfile.VCard
            ? TCGEngine.Games.VCard.VCardFormat.ByName(_gameFormat)?.TurnsPerRound : null;
        // A stage badge shows the active card's stored picture only where the table shows card pictures.
        hud.PictureGame = _artworkGameId;
        hud.Apply(view, player, _presentation, UseStaticScoreBadges, baseline);
    }

    /// <summary>The points that win this VCard match (its format's goal), or null at any other table.</summary>
    public int? VCardPointsToWin => _presentation == MatchPresentationProfile.VCard
        ? TCGEngine.Games.VCard.VCardFormat.ByName(_gameFormat)?.PointsToWin : null;

    private void ApplyHudMotionPreference()
    {
        foreach (var parent in new[] { GetNode<VBoxContainer>("Player"), GetNode<VBoxContainer>("Opponent") })
            foreach (var hud in parent.GetChildren().OfType<DuelPlayerHud>()) hud.SetReducedMotion(UseStaticScoreBadges);
    }
}
