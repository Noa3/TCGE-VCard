// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What the VCard stage's floor is told by the screen: where the pointer is on the table, and which cards landed.
/// </summary>
/// <remarks>
/// <para>
/// <b>The pointer.</b> It counts while it is over the table itself: not over a panel, the hand, the shelf, the reading card
/// or a round button, and not while a menu lies over the match. A held hand card counts wherever it can be dropped. A
/// finger counts only while it touches.
/// </para>
/// <para>
/// <b>The landings.</b> <see cref="VCardStageLandings"/> reads them from the two views the card flights are read from. A
/// card in flight sends its ring when it touches the table, any other at once. Nothing waits for them.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    private readonly Dictionary<CardInstanceId, StageLanding> _stageLandings = new();
    private readonly HashSet<CardInstanceId> _landingsInFlight = new();
    private Control? _floorInput;
    private bool _pointerIsTouch, _pointerPressed;

    /// <summary>Notes what kind of pointer moved last: a finger's position stays behind when it lets go.</summary>
    private void NoteStagePointer(InputEventMouse mouse)
    {
        _pointerIsTouch = mouse.Device == InputEvent.DeviceIdEmulation;
        _pointerPressed = mouse is InputEventMouseButton { ButtonIndex: MouseButton.Left } button ? button.Pressed : (mouse.ButtonMask & MouseButtonMask.Left) != 0;
    }

    private void PointAtStage()
    {
        if (_world.VCardStage is { } stage) stage.PointAt(PointerOnStage(), _pointerIsTouch);
    }

    /// <summary>The point of the table under the pointer (x across, y towards the viewer), or null when it is not on the table.</summary>
    private Vector2? PointerOnStage()
    {
        if (_pointer is null || GameplayBlocked || AltZoomActive || _pointerIsTouch && !_pointerPressed || !IsVisibleInTree()) return null;
        _floorInput ??= GetNode<Control>("BoardInput");
        if (!_floorInput.GetRect().HasPoint(Pointer)) return null;
        // What lies over the table takes the pointer itself; only the piles' own click areas are part of the table. A held
        // hand card keeps the pointer for the hand while it is carried over the stage.
        if (!_hand.HasActiveGesture && GetViewport().GuiGetHoveredControl() is { } over && over != _floorInput && !_zoneHitAreas.IsAncestorOf(over)) return null;
        if (PointerOnRing() || CardShelf is { } shelf && shelf.PanelRect.HasPoint(Pointer) || _previewPanel.Visible && _previewPanel.GetRect().HasPoint(Pointer)) return null;
        foreach (var panel in _stagePanels ??= [GetNode<Control>("Player"), GetNode<Control>("Opponent"), GetNode<Control>("Rail")])
            if (panel.Visible && panel.GetRect().HasPoint(Pointer)) return null;
        _floorArena ??= GetNode<Control>("Arena");
        var point = Pointer - _floorArena.Position;
        var from = _camera.ProjectRayOrigin(point); var way = _camera.ProjectRayNormal(point);
        if (way.Y > -.01f) return null;
        var hit = from - way * (from.Y / way.Y);
        return new Vector2(hit.X, hit.Z);
    }

    private Control[]? _stagePanels;
    private Control? _floorArena;

    /// <summary>Reads what the new view brought onto the stage. Before the flights start, so each can carry its ring.</summary>
    private void ReadStageLandings(PlayerView? previous, PlayerView view, bool baseline)
    {
        if (_world.VCardStage is not { } stage || baseline || previous is null) { _stageLandings.Clear(); _landingsInFlight.Clear(); return; }
        foreach (var landing in VCardStageLandings.Between(previous, view, baseline)) _stageLandings[landing.Card] = landing;
        var (near, far) = VCardStageCues.Combat(previous, view);
        if (near || far) stage.Clash();
        // A combat's wave runs with its blow (VCardStage3D.Strike): sent now, it would tell who wins before the cards have met.
        var held = (near || far) && stage.HoldsCombat;
        if (!held && VCardStageLandings.Point(previous, view, baseline) is { } scored) stage.Point(scored == view.Viewer, afterClash: near || far);
    }

    /// <summary>A card that no flight carries has landed already.</summary>
    private void LandUncarriedCards()
    {
        if (_stageLandings.Count == 0) return;
        foreach (var id in _stageLandings.Keys.Where(id => !_landingsInFlight.Contains(id)).ToArray()) LandOnStage(id);
    }

    private void LandOnStage(CardInstanceId id)
    {
        _landingsInFlight.Remove(id);
        if (!_stageLandings.Remove(id, out var landing) || !IsInsideTree() || _world.VCardStage is not { } stage) return;
        if (_cards.TryGetValue(id, out var actor) && IsInstanceValid(actor)) stage.Land(landing, new Vector2(actor.LandingCenter.X, actor.LandingCenter.Z));
    }

    /// <summary>A card of the Reveal Phase has fallen face up: now the table shows its element.</summary>
    private void RevealOnStage(CardInstanceId id)
    {
        if (!IsInsideTree() || _view is not { } view || _world.VCardStage is not { } stage || !_cards.TryGetValue(id, out var actor) || !IsInstanceValid(actor)) return;
        if (view.Zones.FirstOrDefault(zone => zone.Cards.Any(card => card.Id == id)) is { } place)
            stage.Reveal(VCardStageLandings.Describe(view, id, place.Zone), new Vector2(actor.LandingCenter.X, actor.LandingCenter.Z));
    }
}
