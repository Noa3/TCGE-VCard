// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Where a lesson's anchors are on the screen right now: the board-facing half of a tutorial's contract.
/// </summary>
/// <remarks>
/// <para>
/// <b>Named, resolved anchors in, screen rectangles out.</b> A tutorial's resolver turns the script's
/// seat-relative names (<c>ActiveSpot.Me</c>) into concrete ones (<c>ActiveSpot.P0</c>); this answers for the
/// concrete ones, in global canvas coordinates, from what is actually drawn this frame - a card's projected
/// body, an empty spot's projected footprint, the hand's faces, a seat's panel, the main button. It decides
/// nothing about the lesson; it only says where things are, and says null when one is not there.
/// </para>
/// <para>
/// <b>An empty spot still has a place.</b> The steps point at the Mascot Spot before a Mascot is on it, so a spot
/// without a card answers with the footprint the stage layout gives it (the same slot the stage draws its frame
/// for), projected through the table camera.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    /// <summary>The screen rectangle of one resolved tutorial anchor, or null when this screen has none.</summary>
    public Rect2? TutorialAnchorRect(string anchor)
    {
        if (_view is null || string.IsNullOrEmpty(anchor)) return null;
        var parts = anchor.Split('.');
        PlayerId? seat = parts.Length > 1 && parts[1].StartsWith('P') && int.TryParse(parts[1][1..], out var number)
            ? new PlayerId(number) : null;

        Rect2? local = parts[0] switch
        {
            "Score" when seat is { } owner => Global(HudRect(owner)),
            "EndTurn" => _primary is { } primary && primary.IsVisibleInTree() ? primary.GetGlobalRect() : null,
            // The open question, what is chosen for it and the button that sends the answer.
            "Question" => GetNode<Control>("Rail") is var rail && rail.IsVisibleInTree() ? rail.GetGlobalRect() : null,
            "Hand" when seat is { } owner && owner == _view.Viewer => HandRect(),
            // One card wherever it lies: its face in the hand, or its body on the table.
            "Card" when parts.Length > 1 && long.TryParse(parts[1], out var card) => CardRect(new CardInstanceId(card)),
            "ActiveSpot" when seat is { } owner => SpotRect(VCardRules.ActiveSpot(owner)),
            "PowerLevel" when seat is { } owner => SpotRect(VCardRules.ActiveSpot(owner)),
            "MascotSpot" when seat is { } owner => SpotRect(VCardRules.MascotSpot(owner)),
            "Backstage" when seat is { } owner && parts.Length > 2 && int.TryParse(parts[2], out var slot)
                => SpotRect(VCardRules.BackstageSlot(owner, slot)),
            "WorldSpot" => SpotRect(VCardRules.WorldSpot),
            _ => null,
        };
        return local;
    }

    /// <summary>
    /// Where the open question can be answered on the table: its cards and its spots, in global coordinates. <c>Reach</c> is where
    /// a click has to get through: a hand card lifts under the pointer, so its own place and the strip it rises into belong to it.
    /// </summary>
    public IReadOnlyList<(Rect2 Seen, Rect2 Reach)> AnswerRects()
    {
        if (_view?.PendingDecisions.FirstOrDefault() is not { } decision) return [];
        var places = decision.Options.Where(option => option.Enabled && option.Card is not null).Select(option => (Seen: CardRect(option.Card!.Value), Reach: AnswerReach(option.Card!.Value)));
        places = places.Concat(VCardStageChoices.QuestionSpots(_view, decision).Keys.Select(spot => (SpotRect(spot), SpotRect(spot))));
        return places.Where(place => place is { Seen: not null, Reach: not null }).Select(place => (place.Seen!.Value, place.Reach!.Value)).ToArray();
    }

    private Rect2? AnswerReach(CardInstanceId id) => _hand.TryGetRestRect(id, out var rest)
        ? rest.GrowIndividual(0, _hand.Lift * _hand.GetGlobalTransform().Scale.Y, 0, 0) : CardRect(id);

    /// <summary>True once an answer is chosen and only the main button is left to press.</summary>
    public bool AnswerChosen => _view?.PendingDecisions.FirstOrDefault() is { } decision && _selectedOptions.Count > 0 && ActionSelection.CanConfirm(decision, _selectedOptions);

    /// <summary>What the main button says now, in the player's language.</summary>
    public string MainButtonCaption => _primary.Text.TrimEnd(' ', '→');

    /// <summary>The hand card under the player's finger while it is dragged, in global coordinates.</summary>
    public Rect2? DraggedCardRect => _hand.DraggedRect;

    private Rect2? CardRect(CardInstanceId id) =>
        _hand.TryGetFaceRect(id, out var face) ? face : TableAnchor(id) is { } body ? Global(body) : null;

    private Rect2? Global(Rect2? local) => local is { } rect ? GetGlobalTransform() * rect : null;

    private Rect2? HudRect(PlayerId owner)
    {
        foreach (var parent in new[] { GetNode<VBoxContainer>("Player"), GetNode<VBoxContainer>("Opponent") })
            foreach (var hud in parent.GetChildren().OfType<DuelPlayerHud>())
                if (hud.Name == $"PlayerHud_{owner.Value}" && hud.IsVisibleInTree())
                    return GetGlobalTransform().AffineInverse() * hud.ScoreRect;
        return null;
    }

    /// <summary>Marks the points of the named seats while a lesson speaks about them; every other seat's mark goes.</summary>
    public void PointAtScores(params PlayerId[] seats)
    {
        foreach (var parent in new[] { GetNode<VBoxContainer>("Player"), GetNode<VBoxContainer>("Opponent") })
            foreach (var hud in parent.GetChildren().OfType<DuelPlayerHud>())
                hud.PointAtScore(seats.Any(seat => hud.Name == $"PlayerHud_{seat.Value}"));
    }

    /// <summary>
    /// The viewer's resting hand and the strip a lifted card rises into, in global coordinates. It does not follow a card that
    /// is lifted, dragged or still arriving, so what is built on it stands still.
    /// </summary>
    private Rect2? HandRect()
    {
        Rect2? union = null;
        foreach (var zone in _view!.Zones.Where(zone => zone.Zone == ZoneId.Of(ZoneKind.Hand, _view.Viewer)))
            foreach (var card in zone.Cards)
                if (_hand.TryGetRestRect(card.Id, out var rest))
                    union = union is { } so ? so.Merge(rest) : rest;
        return union is { } hand ? hand.GrowIndividual(0, _hand.Lift * _hand.GetGlobalTransform().Scale.Y, 0, 0) : null;
    }

    /// <summary>The card on a spot, or the spot's projected footprint when it is empty; global coordinates.</summary>
    private Rect2? SpotRect(ZoneId zone)
    {
        var occupant = _view!.Zones.FirstOrDefault(entry => entry.Zone == zone)?.Cards.FirstOrDefault();
        if (occupant is not null && TableAnchor(occupant.Id) is { } body)
            return Global(body);
        if (_fieldLayout?.FirstOrDefault(slot => slot.Id == zone) is not { } placed)
            return null;

        // A card body is 1.3 wide and as deep as the display it shows (CardActor3D), scaled per slot.
        var half = new Vector2(.65f, HalfCardDepth(placed)) * placed.CardScale;
        var area = _tableArena;
        var low = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var high = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (var (x, z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
        {
            var corner = new Vector3(placed.Position.X + x * half.X, placed.Height, placed.Position.Y + z * half.Y);
            if (_camera.IsPositionBehind(corner)) return null;
            var point = _camera.UnprojectPosition(corner) + area.Position;
            low = low.Min(point); high = high.Max(point);
        }
        return Global(new Rect2(low, high - low));
    }
}
