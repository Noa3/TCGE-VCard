// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private TabletopZones3D _tabletopZones = null!;
    private Control _zoneLabels = null!, _zoneHitAreas = null!;
    private readonly Dictionary<ZoneId, ProjectedPileHitArea> _zoneHits = new();
    private readonly Dictionary<ZoneId, Button> _zoneButtons = new();
    private readonly Dictionary<ZoneId, Rect2> _zoneFaceBounds = new();
    private readonly List<Rect2> _zoneProtectedBounds = new(), _zonePlacedLabels = new();
    private readonly List<Vector2[]> _zoneProtectedFaces = new();
    private IReadOnlyList<TabletopZone> _zoneProjection = Array.Empty<TabletopZone>();
    private bool _leaderZones;
    private ZoneId? _inspectedZone;
    private int _zonePage;

    public override void _Notification(int what)
    {
        if (what == NotificationWMWindowFocusIn) _seatPanWindowFocused = true;
        else if (what == NotificationWMWindowFocusOut) _seatPanWindowFocused = false;
        else if (what == NotificationApplicationFocusIn) _seatPanApplicationFocused = true;
        else if (what == NotificationApplicationFocusOut) _seatPanApplicationFocused = false;
        if (what == NotificationWMWindowFocusOut) CloseAltZoom(AltZoomCloseReason.WindowFocusLost);
        else if (what == NotificationApplicationFocusOut) CloseAltZoom(AltZoomCloseReason.ApplicationFocusLost);
        else if (what == NotificationVisibilityChanged && !IsVisibleInTree()) CloseAltZoom(AltZoomCloseReason.MatchHidden);
        if (what == NotificationVisibilityChanged && _historyPanel is { } history && IsInstanceValid(history)
            && history.GetParent() is CanvasLayer historyLayer) historyLayer.Visible = IsInsideTree() && IsVisibleInTree();
        if (what == NotificationWMWindowFocusOut || what == NotificationApplicationFocusOut
            || what == NotificationVisibilityChanged && !IsVisibleInTree()) _seatPanDragging = false;
        if (what == NotificationTranslationChanged && _previewText is not null) UpdatePreviewTextSizeLabel();
        if (what == NotificationTranslationChanged) UpdateVisualPreferenceSaveStatus();
        if (what == NotificationTranslationChanged) UpdateVisualQuickControls();
        if (what == NotificationTranslationChanged && _view is not null)
            Callable.From(RefreshTabletopZoneLanguage).CallDeferred();
    }

    private void RefreshTabletopZoneLanguage()
    {
        // Translation notifications traverse controls; rebuild formatted content after that traversal.
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _view is null) return;
        RefreshConnectionLanguage();
        RefreshDecisionSelectionSummary();
        RefreshAttachmentLanguage();
        if (AltZoomActive && _altZoom.Card is { } zoomCard) _altZoom.SetDescription(DescribePreview(zoomCard));
        RefreshActionLanguage();
        RefreshStackTitle();
        RefreshPublicZoneCaptions();
        RefreshFieldCaptionLanguage();
        ApplyTabletopZones();
        if (TableLayout.IsShared(_view)) BuildSeats(_view);
        RefreshPresenceUi();
        if (_inspectedZone is not null) BuildActions();
    }

    public void SetLeaderZones(bool enabled)
    {
        if (_leaderZones == enabled) return;
        _leaderZones = enabled;
        if (_view is not null) ApplyTabletopZones();
    }

    private void CreateTabletopZones()
    {
        _tabletopZones = new TabletopZones3D { Name = "TabletopZones" }; _world.AddChild(_tabletopZones);
        _tabletopZones.SetPublicBackSource(_world.GetNode<OpponentHands3D>("OpponentHands"));
        _zoneLabels = new Control { Name = "ZoneLabels", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_zoneLabels); _zoneLabels.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MoveChild(_zoneLabels, GetNode("BoardInput").GetIndex() + 1);
        _zoneHitAreas = new Control { Name = "ZoneHitAreas", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_zoneHitAreas); _zoneHitAreas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MoveChild(_zoneHitAreas, GetNode("BoardInput").GetIndex() + 1);
    }

    private void ApplyTabletopZones()
    {
        if (_view is null) return;
        _zoneProjection = TabletopZoneLayout.Build(_view, _leaderZones);
        _tabletopZones.SetPocketStyle(_world.PileDockEnabled, _world.TableAccent);
        _tabletopZones.Apply(_zoneProjection, _known, _presentation);
        foreach (var id in _zoneButtons.Keys.Where(id => !_zoneProjection.Any(z => z.Id == id)).ToArray())
        {
            var old = _zoneButtons[id]; _zoneLabels.RemoveChild(old); old.QueueFree(); _zoneButtons.Remove(id);
            var hit = _zoneHits[id]; _zoneHitAreas.RemoveChild(hit); hit.QueueFree(); _zoneHits.Remove(id);
        }
        foreach (var zone in _zoneProjection)
        {
            if (!_zoneButtons.TryGetValue(zone.Id, out var button))
            {
                var id = zone.Id;
                button = new Button { Name = "Zone_" + id.Kind + "_" + id.Owner!.Value.Value,
                    MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand };
                button.AddThemeStyleboxOverride("normal", MatchStyle.Box(new Color(.025f, .045f, .055f, .94f), MatchStyle.Gold.Darkened(.5f), 4));
                button.AddThemeStyleboxOverride("hover", MatchStyle.Box(MatchStyle.Panel, MatchStyle.Gold, 4));
                button.AddThemeFontSizeOverride("font_size", 12);
                button.Pressed += () => OpenTabletopZone(id);
                button.GuiInput += input => { if (HandlePilePan(input)) button.AcceptEvent(); };
                _zoneLabels.AddChild(button); _zoneButtons.Add(id, button);
                var hit = new ProjectedPileHitArea { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.PointingHand };
                hit.GuiInput += input => {
                    if (HandlePilePan(input)) { hit.AcceptEvent(); return; }
                    if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                    { OpenTabletopZone(id); hit.AcceptEvent(); }
                };
                _zoneHitAreas.AddChild(hit); _zoneHits.Add(id, hit);
            }
            var label = UiLocalization.Text(TableLayout.IsShared(_view) ? zone.ShortLabelKey : zone.LabelKey);
            button.Text = UiLocalization.Text("pile.badge", label, zone.Count);
            var owner = _view.Players.First(p => p.Id == zone.Id.Owner).DisplayName;
            var tooltipKey = TableLayout.IsShared(_view) ? "pile.tooltip.shared" : "pile.tooltip";
            button.TooltipText = UiLocalization.Text(tooltipKey, UiLocalization.Text(zone.LabelKey), owner, zone.Count);
            _zoneHits[zone.Id].TooltipText = button.TooltipText;
            button.AccessibilityName = button.TooltipText;
            button.Size = button.GetCombinedMinimumSize();
        }
        PositionZoneLabels();
    }

    private void PositionZoneLabels()
    {
        if (_view is null) return;
        var area = GetNode<Control>("Arena");
        var playArea = _seats.Count > 0 ? GetNode<Control>("BoardInput").GetRect() : PlaySurfaceRect();
        var bounds = playArea.Grow(-4);
        _zoneFaceBounds.Clear(); _zoneProtectedBounds.Clear(); _zonePlacedLabels.Clear(); _zoneProtectedFaces.Clear();
        foreach (var actor in _cards.Values)
            if (actor.IsVisibleInTree() && !_camera.IsPositionBehind(actor.GlobalPosition))
                ProjectZoneFace(actor, area.Position);
        foreach (var panel in _seatPanels.Values)
            if (panel.IsVisibleInTree()) _zoneProtectedBounds.Add(panel.GetRect().Grow(3));
        if (_hand.CardCount > 0) _zoneProtectedBounds.Add(_hand.GetRect().Grow(40));
        foreach (var name in new[] { "Header", "Overview", "Player", "Opponent" })
        {
            var control = GetNode<Control>(name);
            if (control.IsVisibleInTree()) _zoneProtectedBounds.Add(control.GetRect().Grow(3));
        }
        foreach (var zone in _zoneProjection)
        {
            var pile = _tabletopZones.Piles[zone.Id];
            var hit = _zoneHits[zone.Id];
            var rect = ProjectZoneFace(pile.GetNode<CardActor3D>("Face"), area.Position, !_camera.IsPositionBehind(pile.GlobalPosition), hit);
            _zoneFaceBounds.Add(zone.Id, rect);
            hit.Visible = hit.HasValidFace && !_camera.IsPositionBehind(pile.GlobalPosition) && playArea.Encloses(rect);
        }
        Span<Vector2> candidates = stackalloc Vector2[16];
        ReadOnlySpan<int> gaps = stackalloc int[] { 4, 12, 20, 28, 36, 44, 52, 60 };
        var quietOverview = _presentation.PriorityTable && _seats.Count > 0
            && !_focusedPlayer.HasValue && !_interactionCenter.HasValue;
        foreach (var zone in _zoneProjection)
        {
            var button = _zoneButtons[zone.Id];
            // Empty optional captions are detail, not overview noise. Keep physical inspectors,
            // library/command counts and an already keyboard-focused control available.
            if (quietOverview && zone.Count == 0 && zone.Id.Kind is ZoneKind.Graveyard or ZoneKind.Exile && !button.HasFocus())
            { button.Visible = false; continue; }
            if (OwnDuelTable) { PlaceOwnPileCaption(zone, button, area); continue; }
            var rect = _zoneFaceBounds[zone.Id]; var center = rect.GetCenter(); var size = button.Size;
            // Stay adjacent to the actual top face. No forced clamp onto a card or HUD:
            // congested badges retry next frame, while the physical pile keeps its inspector.
            var placed = false;
            if (_camera.IsPositionBehind(_tabletopZones.Piles[zone.Id].GlobalPosition)) { button.Visible = false; continue; }
            foreach (var gap in gaps)
            {
                candidates[0] = new(center.X - size.X / 2, rect.End.Y + gap);
                candidates[1] = new(center.X - size.X / 2, rect.Position.Y - size.Y - gap);
                candidates[2] = new(rect.End.X + gap, center.Y - size.Y / 2);
                candidates[3] = new(rect.Position.X - size.X - gap, center.Y - size.Y / 2);
                candidates[4] = new(rect.End.X + gap, rect.End.Y + gap);
                candidates[5] = new(rect.Position.X - size.X - gap, rect.End.Y + gap);
                candidates[6] = new(rect.End.X + gap, rect.Position.Y - size.Y - gap);
                candidates[7] = new(rect.Position.X - size.X - gap, rect.Position.Y - size.Y - gap);
                candidates[8] = new(rect.End.X + gap, rect.End.Y - size.Y);
                candidates[9] = new(rect.End.X + gap, rect.Position.Y);
                candidates[10] = new(rect.Position.X - size.X - gap, rect.End.Y - size.Y);
                candidates[11] = new(rect.Position.X - size.X - gap, rect.Position.Y);
                candidates[12] = new(rect.Position.X, rect.End.Y + gap);
                candidates[13] = new(rect.End.X - size.X, rect.End.Y + gap);
                candidates[14] = new(rect.Position.X, rect.Position.Y - size.Y - gap);
                candidates[15] = new(rect.End.X - size.X, rect.Position.Y - size.Y - gap);
                foreach (var position in candidates)
                {
                    var candidate = new Rect2(position, size);
                    if (!ZoneBadgeFits(candidate, bounds)) continue;
                    button.Position = position; placed = true; _zonePlacedLabels.Add(candidate.Grow(3)); break;
                }
                if (placed) break;
            }
            button.Visible = placed;
        }
    }

    private Rect2 ProjectZoneFace(CardActor3D actor, Vector2 origin, bool protect = true, ProjectedPileHitArea? hit = null)
    {
        Span<Vector3> corners = stackalloc Vector3[4];
        actor.CopyHitCorners(corners);
        var points = new Vector2[4];
        for (var i = 0; i < points.Length; i++)
            points[i] = _camera.UnprojectPosition(actor.ToGlobal(corners[i])) + origin;
        if (protect) _zoneProtectedFaces.Add(points);
        var rect = new Rect2(points[0], Vector2.Zero);
        foreach (var point in points) rect = rect.Expand(point);
        hit?.SetFace(points, rect);
        return rect;
    }

    private bool ZoneBadgeFits(Rect2 candidate, Rect2 area)
    {
        if (!area.Encloses(candidate)) return false;
        foreach (var obstacle in _zoneProtectedBounds) if (obstacle.Intersects(candidate)) return false;
        foreach (var obstacle in _zonePlacedLabels) if (obstacle.Intersects(candidate)) return false;
        foreach (var face in _zoneProtectedFaces)
            if (ZoneBadgeGeometry.Intersects(face, candidate.Grow(3))) return false;
        return true;
    }

    private bool OverTabletopZone(Vector2 pointer) => _zoneButtons.Values.Any(b => b.Visible && b.GetRect().HasPoint(pointer))
        || _zoneHits.Values.Any(b => b.Visible && b._HasPoint(pointer - b.Position));

    private void OpenTabletopZone(ZoneId id)
    {
        // Browsing a graveyard must not erase an action that can target one of its public objects.
        var retainTargetedAction = id.Kind == ZoneKind.Graveyard && _view is not null && _pending is not null
            && _view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Graveyard).SelectMany(zone => zone.Cards)
                .Any(card => ActionSelection.ForGraveyardTarget(_view, _pending, card.Id) is not null);
        _inspectedZone = id; _zonePage = 0; if (!retainTargetedAction) _pending = null; _cardFilter = null;
        if (id.Owner is { } owner) FocusPlayer(owner);
        Preview(null); BuildActions();
    }

    private bool BuildZoneInspector()
    {
        if (_inspectedZone is not { } id || _view is null) return false;
        var zone = _zoneProjection.FirstOrDefault(z => z.Id == id);
        if (zone is null) { _inspectedZone = null; return false; }
        Empty(_actions);
        var owner = _view.Players.First(p => p.Id == id.Owner).DisplayName;
        _actions.AddChild(new Label { Text = UiLocalization.Text("pile.inspector.title", UiLocalization.Text(zone.LabelKey), zone.Count),
            Name = "ZoneInspectorTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _actions.AddChild(new Label { Text = owner, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _actions.AddChild(new Label { Text = UiLocalization.Text("pile.inspector.counts", zone.VisibleCards.Count, Math.Max(0, zone.Count - zone.VisibleCards.Count)),
            Name = "ZoneInspectorCounts", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        const int pageSize = 12;
        var pages = Math.Max(1, (zone.VisibleCards.Count + pageSize - 1) / pageSize);
        _zonePage = Math.Clamp(_zonePage, 0, pages - 1);
        var visiblePage = zone.VisibleCards.Skip(_zonePage * pageSize).Take(pageSize).ToArray();
        var actionable = ActionSelection.ForCards(_view, visiblePage.Select(r => r.Id));
        foreach (var reference in visiblePage)
        {
            _known.TryGetValue(reference.Id, out var card);
            var inspect = MatchStyle.Button(card?.Name ?? reference.Name ?? "pile.inspector.revealed_card");
            inspect.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            inspect.TooltipText = inspect.Text;
            BindPublicCardPreview(inspect, reference.Id, clearOnExit: true);
            _actions.AddChild(inspect);
            if (_pending is { } pending && ActionSelection.ForGraveyardTarget(_view, pending, reference.Id) is { } targetOffer)
            {
                var snapshot = _view;
                var target = MatchStyle.Button(UiLocalization.Text("pile.inspector.select_target", reference.Id.Value), true);
                target.Name = "ZoneInspectorTarget_" + reference.Id.Value;
                Fit(target); target.Disabled = _sending;
                BindPublicCardPreview(target, reference.Id, clearOnExit: true);
                target.Pressed += () =>
                {
                    if (!CanUseInteractionButton(target) || !ReferenceEquals(snapshot, _view) || !ReferenceEquals(pending, _pending)
                        || _inspectedZone != id || !ReferenceEquals(targetOffer, ActionSelection.ForGraveyardTarget(snapshot, pending, reference.Id))) return;
                    _inspectedZone = null; _cardFilter = targetOffer.Action is ActivateAbilityAction activation
                        ? activation.Card : ((PlayCardAction)targetOffer.Action).Card; _page = 0;
                    SelectAction(targetOffer);
                };
                _actions.AddChild(target);
            }
            if (actionable.Contains(reference.Id))
            {
                var actions = MatchStyle.Button("pile.inspector.server_actions", true); actions.Name = "ZoneInspectorActions_" + reference.Id.Value;
                actions.Pressed += () => { _inspectedZone = null; _cardFilter = reference.Id; _page = 0; BuildActions(); };
                _actions.AddChild(actions);
            }
        }
        if (zone.Count == 0) _actions.AddChild(new Label { Text = "pile.inspector.empty", Name = "ZoneInspectorEmpty" });
        if (pages > 1)
        {
            var next = MatchStyle.Button(UiLocalization.Text("pile.inspector.next", _zonePage + 1, pages)); next.Name = "ZoneInspectorNext";
            next.Pressed += () => { _zonePage = (_zonePage + 1) % pages; BuildActions(); };
            _actions.AddChild(next);
        }
        var close = MatchStyle.Button("pile.inspector.back"); close.Name = "ZoneInspectorBack";
        close.Pressed += Cancel; _actions.AddChild(close);
        GetNode<Label>("Rail/Content/Hint").Text = "pile.inspector.hint";
        _primary.Disabled = true; _primary.Text = "pile.inspector.view"; _cancel.Visible = true; _cancel.Disabled = false;
        return true;
    }
}
