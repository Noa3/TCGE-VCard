// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Lets cards travel between the places of the table, and announces whose turn begins.</summary>
public partial class MatchScreen
{
    private CardFlightLayer _flights = null!;
    private TurnSplash _turnSplash = null!;
    private readonly Dictionary<CardInstanceId, Rect2> _travelStarts = new();
    internal CardFlightLayer Flights => _flights;
    internal TurnSplash TurnAnnouncement => _turnSplash;
    private bool TravelEnabled => UiMotion.Enabled && !_world.ReducedMotion && _world.Quality > 0 && IsVisibleInTree();

    private void InitializeCardTravel()
    {
        _flights = new CardFlightLayer { Name = "CardFlights" }; AddChild(_flights);
        _turnSplash = new TurnSplash(); AddChild(_turnSplash);
        // Above the table, the hand and the rail with the stack; below a card's large view and everything a player opens.
        MoveChild(_flights, _previewPanel.GetIndex()); MoveChild(_turnSplash, _flights.GetIndex());
    }

    /// <summary>Where every card is seen now, before the new view moves or removes it.</summary>
    private void CaptureTravelStarts()
    {
        _travelStarts.Clear();
        if (!TravelEnabled || _view is null) return;
        foreach (var id in _hand.CardIds) if (_hand.TryGetFaceRect(id, out var rect)) _travelStarts[id] = ToLocal(rect);
        foreach (var (id, actor) in _cards) if (BoardRect(actor, landing: false) is { } rect) _travelStarts[id] = rect;
    }

    private void ApplyCardTravel(PlayerView? previous, PlayerView view, bool baseline)
    {
        if (!TravelEnabled) { _flights.Finish(); _turnSplash.Dismiss(); _travelStarts.Clear(); return; }
        _flights.SetProfile(_presentation);
        var travels = previous is null ? CardTravels.OpeningDeal(view) : baseline ? Array.Empty<CardTravel>() : CardTravels.Between(previous, view);
        if (previous is null) travels = VCardOpeningTravels(view).Concat(travels).ToArray();
        var dealt = 0;
        foreach (var travel in travels)
        {
            Rect2? seen = travel.From.Card is { } left && _travelStarts.TryGetValue(left, out var rect) ? rect : null;
            var (origin, to) = (travel.From, travel.To);
            // The first view arrives before the screen has its size; what it deals finds its places a frame later.
            if (previous is not null && (seen is null && PlaceRect(origin) is null || PlaceRect(to) is null)) continue;
            var card = travel.Card is { } id ? _known.GetValueOrDefault(id) ?? previous?.AllKnownCards.FirstOrDefault(known => known.Id == id) : null;
            // The first hand waits for the table to show through the fading room.
            var delay = travel.From.Place == TravelPlace.Library ? (previous is null ? UiMotion.Match * .6f : 0) + dealt++ * .07f : 0;
            // On the stack list and in a pile the card becomes a row or the top of the pile: it dissolves into it.
            var dissolve = to.Place is TravelPlace.Stack or TravelPlace.Library || to.Place == TravelPlace.Hand && to.Zone.Owner != view.Viewer;
            Hold(to, true);
            if (to.Place == TravelPlace.Board && to.Card is { } sounding && _arrivals.Contains(sounding)) _soundsInFlight.Add(sounding);
            if (to.Card is { } carried && _stageLandings.ContainsKey(carried)) _landingsInFlight.Add(carried);
            _flights.Launch(new CardFlightLayer.Flight(card, travel.FaceUpAtStart, travel.FaceUpAtEnd, seen,
                () => PlaceRect(origin), () => PlaceRect(to),
                delay, _presentation == MatchPresentationProfile.Speed ? .26f : .36f, dissolve, () =>
                {
                    Hold(to, false);
                    if (to.Card is { } touching) SoundLanding(touching);
                    if (to.Card is { } landed) LandOnStage(landed); // MatchScreen.VCardFloor: the ring starts as it touches the table
                }));
        }

        _travelStarts.Clear();
        if (!baseline && !_replayMode && TurnSplash.Begins(previous, view))
        {
            // An entrance or a combat comes first, and only the turn that still runs then is announced.
            AfterVCardShow(() => { if (IsInsideTree() && ReferenceEquals(_view, view) || !VCardShowPlaying && _view?.TurnNumber == view.TurnNumber) Announce(); });
            void Announce() => _turnSplash.Announce(view, _presentation, PlaySurfaceRect());
        }
        else if (view.Outcome is not null) _turnSplash.Dismiss();
    }

    /// <summary>The card at the end of the flight is not painted twice while it is still on its way.</summary>
    private void Hold(TravelStop stop, bool held)
    {
        if (stop.Card is not { } id) return;
        if (stop.Place == TravelPlace.Hand && IsInstanceValid(_hand)) _hand.SetInFlight(id, held);
        else if (stop.Place == TravelPlace.Board && _cards.TryGetValue(id, out var actor) && IsInstanceValid(actor)) actor.SetInFlight(held);
    }

    private Rect2? PlaceRect(TravelStop stop)
    {
        if (_view is null) return null;
        switch (stop.Place)
        {
            case TravelPlace.Hand when stop.Card is { } held && stop.Zone.Owner == _view.Viewer:
                return _hand.TryGetRestRect(held, out var rest) ? ToLocal(rest) : null;
            case TravelPlace.Board when stop.Card is { } placed:
                return _cards.TryGetValue(placed, out var actor) ? BoardRect(actor, landing: true) : null;
            case TravelPlace.Stack:
                return StackRect();
            case TravelPlace.Hand when stop.Zone.Owner is { } opponent && _world.GetNode<OpponentHands3D>("OpponentHands").Anchor(opponent) is { } fan:
                return Around(fan, 1.0f);
            case TravelPlace.Library or TravelPlace.Pile when _tabletopZones.Piles.TryGetValue(stop.Zone, out var pile):
                return Around(pile.ToGlobal(Vector3.Up * .3f), 1.82f * pile.Scale.Z);
        }

        // No pile of its own on this table (shared tables, a variant's pile): the owner's crest stands for it.
        return stop.Zone.Owner is { } owner ? EndpointRect(new TableEndpoint(null, owner)) : null;
    }

    private Rect2? StackRect()
    {
        var scroll = GetNode<ScrollContainer>("Rail/Content/StackScroll");
        var place = scroll.IsVisibleInTree() ? (Control)scroll : GetNode<Label>("Rail/Content/StackTitle");
        if (!place.IsVisibleInTree()) return null;
        var rect = ToLocal(place.GetGlobalRect());
        return new Rect2(rect.GetCenter() - new Vector2(35, 49), new Vector2(70, 98));
    }

    private Rect2? BoardRect(CardActor3D actor, bool landing)
    {
        if (!IsInstanceValid(actor) || !actor.IsInsideTree() || actor.IsQueuedForDeletion()) return null;
        return Around(landing ? actor.LandingCenter : actor.VisibleFaceCenter, Math.Max(actor.Footprint.X, actor.Footprint.Y) * actor.GlobalBasis.Z.Length());
    }

    /// <summary>A card-shaped rectangle around a point of the table, as tall as that length looks there.</summary>
    private Rect2? Around(Vector3 point, float length)
    {
        if (_camera.IsPositionBehind(point)) return null;
        var center = _camera.UnprojectPosition(point);
        var along = _camera.GlobalBasis.X.Normalized() * length;
        var height = center.DistanceTo(_camera.UnprojectPosition(point + along));
        if (!float.IsFinite(height) || height <= 0) return null;
        var size = new Vector2(height * CardFace.FaceSize.X / CardFace.FaceSize.Y, height);
        return new Rect2(center + GetNode<Control>("Arena").Position - size / 2, size);
    }

    private Rect2 ToLocal(Rect2 global) => new(global.Position - GlobalPosition, global.Size);
}
