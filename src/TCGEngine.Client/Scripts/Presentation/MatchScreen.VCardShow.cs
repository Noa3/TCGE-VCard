// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The match screen's side of the VCard show (<see cref="VCardShowLayer"/>): which moments of the received views it plays,
/// and what waits until it is over - the band announcing the turn, the cards that turn face up after the Active VTuber, and
/// the question their effects ask. A press ends the show, so nothing waits longer than the player wants to watch.
/// </summary>
public partial class MatchScreen
{
    private VCardShowLayer? _show;
    private readonly List<(CardActor3D Actor, CardInstanceId Id)> _flipsAfterShow = new();

    /// <summary>
    /// Not with reduced motion, in a replay or in a scripted check that compares still pictures. At the lowest quality as well:
    /// it moves one card and a few pictures, and a lesson that raises the curtain has to show somebody.
    /// </summary>
    private bool VCardShowEnabled => _presentation == MatchPresentationProfile.VCard && UiMotion.Enabled && !_world.ReducedMotion
        && IsVisibleInTree() && !_replayMode;

    /// <summary>
    /// Reduced motion keeps a still, short picture of a point, a match point and the end of a match; replays and scripted
    /// checks without <c>--motion</c> keep none.
    /// </summary>
    private bool VCardStillShow => _presentation == MatchPresentationProfile.VCard && !UiMotion.Scripted
        && (UiMotion.Reduced || _world.ReducedMotion) && IsVisibleInTree() && !_replayMode;

    /// <summary>True while an entrance or a combat is shown over the table.</summary>
    public bool VCardShowPlaying => _show is { Playing: true };

    /// <summary>The show, for checks; null before its first moment.</summary>
    public VCardShowLayer? VCardShow => _show;

    /// <summary>For checks: every card of the table is visible and in its own place, none is held by a movement.</summary>
    public bool StageCardsAtRest => _cards.Values.Where(actor => IsInstanceValid(actor) && !actor.IsQueuedForDeletion()).All(actor => actor.AtRest);

    /// <summary>Runs something when the show is over, or at once.</summary>
    public void AfterVCardShow(Action action) { if (_show is { } show) show.Then(action); else action(); }

    private VCardShowLayer ShowLayer()
    {
        if (_show is not null) return _show;
        // Above the hand, whose lifted cards draw up to 90; below a lesson's veil, dialogs and the pause menu.
        _show = new VCardShowLayer { ZIndex = 120 };
        AddChild(_show); MoveChild(_show, _turnSplash.GetIndex() + 1);
        _show.Connect(new VCardShowLayer.Table(_camera, _world,
            id => _cards.TryGetValue(id, out var actor) && IsInstanceValid(actor) && !actor.IsQueuedForDeletion() && actor.IsInsideTree() ? actor : null,
            point => _camera.UnprojectPosition(point) + GetNode<Control>("Arena").Position, LandEntrance, MeetInCombat,
            _ => { if (IsInsideTree()) _audio.PlayNow(new(MatchSoundKind.Attack)); },
            near => GetNodeOrNull<VBoxContainer>(near ? "Player" : "Opponent")?.GetChildren().OfType<DuelPlayerHud>().FirstOrDefault()?.VCardBadge,
            () => _world.VCardStage,
            _ => { if (IsInsideTree()) _audio.PlayNow(new(MatchSoundKind.Arrival)); }));
        _show.Finished += AfterEntrances;
        return _show;
    }

    /// <summary>Reads the moments of a new view. Before the flights start, so the turn's band can wait for them.</summary>
    /// <param name="reconnected">The view does not follow from the last one. (The view that ends a match does: its combat is shown.)</param>
    private void QueueVCardShow(PlayerView? previous, PlayerView view, bool reconnected)
    {
        QueueMoments(previous, view, reconnected);
        // Cards stand on their edge until an entrance is over: without one they turn now.
        if (!VCardShowPlaying && _flipsAfterShow.Count > 0) AfterEntrances();
    }

    private void QueueMoments(PlayerView? previous, PlayerView view, bool reconnected)
    {
        var still = !VCardShowEnabled && VCardStillShow;
        if (!VCardShowEnabled && !still || previous is not null && reconnected)
        {
            _show?.Finish();
            StrikeUnshown(previous, view);
            // Without the picture of a combat its blow is heard with the view.
            if (!reconnected && VCardMoments.Duel(previous, view) is not null) _audio.PlayNow(new(MatchSoundKind.Block));
            return;
        }
        var duel = VCardMoments.Duel(previous, view);
        var entrances = still ? [] : VCardMoments.Entrances(previous, view).Where(entrance => _cards.ContainsKey(entrance.Card)).ToArray();
        var finale = VCardMoments.Finale(previous, view);
        var call = VCardMoments.MatchPointReached(previous, view, VCardPointsToWin);
        if (duel is null) StrikeUnshown(previous, view);
        if (duel is null && entrances.Length == 0 && finale is null && call == default) return;
        // The match went on while the last moment was still shown: it makes room for the new one.
        _show?.Finish();
        if (duel is not null) ShowLayer().Play(duel, still ? null : finale, call, still);
        else if (call != default)
            ShowLayer().Play(call, Seat(view, true), Seat(view, false), still);
        if (finale is not null && (duel is null || still)) ShowLayer().Play(finale, still);
        foreach (var entrance in entrances) ShowLayer().Play(entrance);
    }

    private static string Seat(PlayerView view, bool near) =>
        view.Players.FirstOrDefault(player => player.Id == view.Viewer == near)?.DisplayName ?? "";

    /// <summary>A combat the stage held back for the show that no show will fight out lights the stage now.</summary>
    private void StrikeUnshown(PlayerView? previous, PlayerView view)
    {
        if (_world.VCardStage is not { HoldsCombat: true } stage) return;
        var (near, far) = VCardStageCues.Combat(previous, view);
        if (near || far) stage.Strike(near && far ? 0 : near ? 1 : -1, view.Outcome is not null);
    }

    /// <summary>The cards that lie face down on the stage in a match's first view come from their decks, like the opening hand.</summary>
    private IEnumerable<CardTravel> VCardOpeningTravels(PlayerView view)
    {
        if (_presentation != MatchPresentationProfile.VCard || view.TurnNumber > 1 || view.Outcome is not null) return [];
        return VCardStageCues.FaceDown(view).Keys.Select(id => (Id: id, view.Zones.First(zone => zone.Cards.Any(card => card.Id == id)).Zone))
            .Where(entry => entry.Zone.Owner is not null)
            .Select(entry => new CardTravel(new TravelStop(TravelPlace.Library, ZoneId.Of(ZoneKind.Library, entry.Zone.Owner!.Value), null),
                new TravelStop(TravelPlace.Board, entry.Zone, entry.Id), false, false));
    }

    /// <summary>The card touches its spot: its ring runs over the floor, its stage lights up and the audience cheers.</summary>
    private void LandEntrance(VCardEntrance entrance)
    {
        if (!IsInsideTree() || _view is not { } view || _world.VCardStage is not { } stage || !_cards.TryGetValue(entrance.Card, out var actor) || !IsInstanceValid(actor)) return;
        _landingsInFlight.Remove(entrance.Card); _stageLandings.Remove(entrance.Card);
        if (view.Zones.FirstOrDefault(zone => zone.Cards.Any(card => card.Id == entrance.Card)) is { } place)
            stage.Land(VCardStageLandings.Describe(view, entrance.Card, place.Zone), new Vector2(actor.LandingCenter.X, actor.LandingCenter.Z));
        stage.Cheer(entrance.Near);
        _audio.PlayNow(new(MatchSoundKind.Arrival, entrance.Card));
    }

    /// <summary>Both cards meet: the blow is heard, and the winner's side of the house rises.</summary>
    private void MeetInCombat(VCardDuel duel)
    {
        if (!IsInsideTree()) return;
        _audio.PlayNow(new(MatchSoundKind.Block));
        ReleaseParty();
        if (_world.VCardStage is not { } stage) return;
        if (duel.Winner >= 0) stage.Cheer(true);
        if (duel.Winner <= 0) stage.Cheer(false);
    }

    /// <summary>True when this card's turning face up is its entrance and not only a flip.</summary>
    private bool EntersWithShow(PlayerView view, CardInstanceId id) =>
        VCardShowEnabled && view.Zones.Any(zone => zone.Zone.Kind == ZoneKind.ActiveSpot && zone.Cards.Any(card => card.Id == id));

    private void AfterEntrances()
    {
        if (!IsInsideTree()) return;
        for (var index = 0; index < _flipsAfterShow.Count; index++)
            if (IsInstanceValid(_flipsAfterShow[index].Actor)) FlipUp(_flipsAfterShow[index].Actor, _flipsAfterShow[index].Id, index * RevealStagger);
        var turning = _flipsAfterShow.Count; _flipsAfterShow.Clear();
        if (!VCardRevealHoldActive) return;
        // The question waited for the show; now only for the cards that still turn.
        _revealHoldUntil = turning == 0 ? 0 : Time.GetTicksMsec() + (ulong)(((turning - 1) * RevealStagger + .5f) * 1000);
        if (_view is not null) BuildActions();
    }
}
