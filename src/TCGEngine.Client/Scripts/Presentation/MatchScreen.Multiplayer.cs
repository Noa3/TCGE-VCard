// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private IReadOnlyList<TableSeat> _seats = Array.Empty<TableSeat>();
    private readonly Dictionary<PlayerId, Control> _seatPanels = new();
    private readonly Dictionary<PlayerId, Vector2> _seatAnchors = new();
    private readonly PlayerScoreChangeTracker _seatScoreChanges = new();
    private Vector3 _cameraTarget = new(0, 24, 8);
    private float _cameraSize = 19;
    private Basis _cameraTargetBasis = Basis.FromEuler(new Vector3(-Mathf.Pi / 4, 0, 0));
    private Basis _cameraRotationTarget, _cameraRotationLast;
    private Quaternion _cameraRotationStart;
    private double _cameraRotationAge;
    private bool _cameraRotationInitialized;
    private PlayerId? _focusedPlayer;
    public PlayerId? FocusedPlayer => _focusedPlayer;
    public IReadOnlyDictionary<PlayerId, Vector2> SeatAnchors => _seatAnchors;

    private static readonly Vector3 PriorityDuelEye = new(0, 18.3f, 6);
    private bool HasDuelOverlay => _presentation.PriorityTable && _view?.Players.Count == 2;
    private bool HasPriorityOverlay => _presentation.PriorityTable && _view?.Players.Count is >= 2 and <= 6;

    // Rendering may continue under the HUD; interactive labels and readers must not.
    private Rect2 PlaySurfaceRect()
    {
        var area = GetNode<Control>("Arena").GetRect();
        area.End = new Vector2(GetNode<Control>("BoardInput").GetRect().End.X, area.End.Y);
        return area;
    }

    private void ConfigureTable(PlayerView view)
    {
        var shared = TableLayout.IsShared(view);
        var seats = shared ? TableLayout.Seats(view) : Array.Empty<TableSeat>();
        var layoutChanged = !_seats.Select(s => s.Player).SequenceEqual(seats.Select(s => s.Player));
        _seats = seats;
        // A packet is not a camera command. Keep a manually chosen frame until overview
        // is requested, or the viewer-relative seat layout actually changes.
        if (layoutChanged) { _focusedPlayer = null; _interactionCenter = null; _seatZoomStep = 0; ResetSeatPan(); }
        GetNode<Control>("Overview").Visible = _focusedPlayer.HasValue || _interactionCenter.HasValue;
        UpdateFocusedZoomControls();
        GetNode<Control>("Player").Visible = !shared;
        GetNode<Control>("Opponent").Visible = !shared;
        GetNode<Control>("Seats").Visible = shared;
        if (!shared) { Empty(GetNode("Seats")); _seatPanels.Clear(); _seatAnchors.Clear(); }
        var input = GetNode<Control>("BoardInput");
        input.OffsetRight = HasDuelOverlay ? -266f : -316f;
        GetNode<Control>("Rail").OffsetLeft = input.OffsetRight + 10f;
        input.OffsetTop = shared ? 54 : 72;
        input.OffsetBottom = -290;
        if (shared)
        {
            _camera.Projection = Camera3D.ProjectionType.Orthogonal;
            _camera.KeepAspect = Camera3D.KeepAspectEnum.Height;
            if (layoutChanged)
            {
                _camera.Position = new Vector3(0, 24, 24);
                _camera.LookAt(Vector3.Zero, Vector3.Up);
            }
        }
        else
        {
            _camera.Projection = Camera3D.ProjectionType.Perspective;
            _camera.Position = _presentation.PriorityTable ? PriorityDuelEye : new Vector3(0,17.5f,10.5f);
            _camera.LookAt(Vector3.Zero, Vector3.Up);
        }
        _world.SetSharedTable(shared ? view.Players.Count : 0);
        ConfigurePresentation(view);
        // The hand is a transparent overlay, not a separate black-backed UI strip.
        // BoardInput retains the reserved play region; rendering continues underneath.
        // This runs for every view: the area goes to its final size in one step. Each size in between would make the renderer
        // throw away and build again every buffer of the table, the indirect light included, in the middle of a move.
        var arena = GetNode<Control>("Arena");
        var ownPicture = HasStageOverlay || OwnDuelTable;
        arena.OffsetTop = shared ? 54 : 0;
        arena.OffsetBottom = shared || HasDuelOverlay || ownPicture ? 0 : -70;
        arena.OffsetRight = HasPriorityOverlay || ownPicture ? 0 : input.OffsetRight;
        if (_fieldLayout is not null)
        {
            _camera.Position = new Vector3(0, 18.5f, 8);
            _camera.LookAt(new Vector3(0, 0, 1.65f), Vector3.Up);
        }
        if (OwnDuelTable) ConfigureOwnDuelTable();
        else ConfigureStageOverlay();
        ResizeArena();
    }

    private void ApplySharedBoard(PlayerView view, bool first, IReadOnlySet<CardInstanceId> actionable)
    {
        _world.BeginCourtLayout();
        var byController = view.Zones.Where(z => TableLayout.IsBoard(z.Zone.Kind))
            .SelectMany(z => z.Cards.Select(r => (Reference: r, Controller: TableLayout.VisibleController(z, r, _known))))
            .DistinctBy(e => e.Reference.Id).ToArray();
        foreach (var seat in _seats)
            Place(byController.Where(e => e.Controller == seat.Player).Select(e => e.Reference).ToArray(), seat.X, seat.Z,
                TableGeometry.BattlefieldWidth, TableGeometry.BattlefieldDepth, seat.Yaw);
        Place(byController.Where(e => e.Controller is null || !_seats.Any(s => s.Player == e.Controller)).Select(e => e.Reference).ToArray(), 0, 0, 4.2f, 2.8f);
        _world.RefreshCourtClearings();

        void Place(CardRefView[] items, float centerX, float centerZ, float width, float depth, float yaw = 0)
        {
            if (items.Length == 0) return;
            var center = new System.Numerics.Vector2(centerX, centerZ);
            // Only real public seat sectors use the wedge; unassigned legacy objects retain
            // their central fallback rather than being given an invented owning seat.
            var sector = _seats.Any(s => s.X == centerX && s.Z == centerZ);
            var rowLayout = sector ? SharedBattlefieldPacking.SelectRows(items.Length, _seats.Count, center, yaw,
                items.Select(r => r.Revealed && _known.TryGetValue(r.Id, out var c)
                    && c.Types.Any(t => t.Equals("Land", StringComparison.OrdinalIgnoreCase))).ToArray()) : null;
            var grid = rowLayout is null ? SharedBattlefieldPacking.Select(items.Length, width, depth, _seats.Count, center, yaw) : default;
            var columns = grid.Columns; var rows = grid.Rows; var scale = rowLayout?.Scale ?? grid.Scale;
            for (var i = 0; i < items.Length; i++)
            {
                var reference = items[i];
                if (!_cards.TryGetValue(reference.Id, out var actor))
                {
                    actor = _actorScene.Instantiate<CardActor3D>();
                    _world.GetNode<Node3D>("Cards").AddChild(actor); _cards.Add(reference.Id, actor);
                    actor.Position = new Vector3(centerX, .3f, centerZ);
                    actor.SetDisplayMode(_cardMode);
                }
                _known.TryGetValue(reference.Id, out var card);
                actor.SetCard(reference, card, _presentation); actor.Scale = Vector3.One * scale;
                // Columns run along this table edge; rows advance from the owner toward the center.
                var local = rowLayout?.Positions[i] ?? new System.Numerics.Vector2(i % columns - (columns - 1) * .5f,
                    (rows - 1) * .5f - i / columns) * (SharedBattlefieldPacking.Pitch * scale);
                var position = TableGeometry.FromSeatLocal(new System.Numerics.Vector2(centerX, centerZ), local, yaw);
                if (_presentation.PriorityTable)
                    _world.ReserveCourtPath(new(actor.Position.X,actor.Position.Z), new(position.X,position.Y), actor.Footprint.Length() * scale * .5f);
                actor.MoveTo(new Vector3(position.X, .1f, position.Y),
                    yaw + (reference.IsTapped ? -Mathf.Pi / 2 : 0), first || _world.ReducedMotion);
                actor.SetHighlight(actionable.Contains(reference.Id), false, false);
            }
        }
    }

    private void BuildSeats(PlayerView view)
    {
        var heightChanged = false;
        var root = GetNode("Seats");
        foreach (var id in _seatPanels.Keys.Where(id => !_seats.Any(s => s.Player == id)).ToArray())
        {
            var retired = _seatPanels[id]; root.RemoveChild(retired); retired.QueueFree(); _seatPanels.Remove(id);
        }
        var childIndex = 0;
        foreach (var seat in _seats)
        {
            var player = view.Players.Single(p => p.Id == seat.Player);
            if (!_seatPanels.TryGetValue(player.Id, out var existing))
            {
                var id = player.Id;
                var created = MatchStyle.Button("");
                created.Name = "Seat" + id.Value;
                created.CustomMinimumSize = new Vector2(180, 56);
                created.AddThemeFontSizeOverride("font_size", 15);
                created.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                created.ClipText = true;
                created.ToggleMode = true;
                created.Size = new Vector2(180, 56);
                // This box is owned by the button; update its border rather than replacing
                // five native style resources and the focused control on each view.
                created.AddThemeStyleboxOverride("normal", MatchStyle.Box(new Color(UiLook.Now.Ink + "ef"), new Color(UiLook.Now.SeatEdge), 6));
                created.Pressed += () => ChoosePlayerSeat(created, id);
                root.AddChild(created); _seatPanels.Add(id, created); existing = created;
            }
            var button = (Button)existing;
            var previousHeight = button.Size.Y;
            var score = player.ScoreIsPublic || player.Id == view.Viewer ? player.Score.ToString() : "?";
            var seatNotes = PlayerHudPresentation.SeatNotes(view, player, score, _artworkGameId, UiLocalization.Text);
            var caption = PlayerHudPresentation.SeatCaptionKey(view, player, _presentation);
            // Rebuild every public text field from this view; reuse must not retain a
            // formerly visible score, old name, hand count or viewer-relative seat number.
            var change = _seatScoreChanges.For(player.Id);
            var signedChange = change.ToString("+0;-0", System.Globalization.CultureInfo.InvariantCulture);
            var displayedScore = change == 0 ? score : UiLocalization.Text("match.seat.score_with_change", score, signedChange);
            button.Text = UiLocalization.Text(caption, displayedScore, seat.Number, player.DisplayName, player.HandSize);
            button.TooltipText = UiLocalization.Text("match.seat.tooltip", player.DisplayName, score,
                ResultPresentation.ScoreCaptionKey(view.Score.Id) is { } scoreKey ? UiLocalization.Text(scoreKey) : TCGEngine.Client.Localization.ServerTextLocalization.Localize(view.Score.DisplayName), player.HandSize);
            ResetPlayerSeatAppearance(button,
                player.HasLost ? MatchStyle.Danger : PlayerHudPresentation.SeatHasInput(view, player) ? MatchStyle.Mint
                    : view.ActivePlayer == player.Id ? MatchStyle.Gold : new Color(UiLook.Now.SeatEdge));
            ApplyPlayerSeatChoice(button, view, player, displayedScore);
            if (change != 0) button.TooltipText += "\n" + UiLocalization.Text("match.seat.score_change", signedChange);
            if (seatNotes.Badge.Length > 0) button.Text += "\n" + seatNotes.Badge;
            if (seatNotes.Tooltip.Length > 0) button.TooltipText += "\n\n" + seatNotes.Tooltip;
            if (_presentation.PriorityTable) {
                var marks = PlayerMonuments.Read(player);
                button.TooltipText += PlayerMonuments.Tooltip(marks);
                var offices = PlayerMonuments.Offices(marks);
                if (offices.Length>0) button.Text += "\n" + offices;
            }
            // Three-line role/target captions must fit the real theme, including hover padding.
            FitPlayerSeatCaption(button);
            heightChanged |= button.Size.Y != previousHeight;
            // Preserve the original viewer-relative traversal order without replacing controls.
            if (button.GetIndex() != childIndex) root.MoveChild(button, childIndex);
            childIndex++;
        }
        // Focused framing depends on that panel's height, even when another remains tallest.
        if (heightChanged)
            ResizeSharedTable();
        else PositionSeats();
    }

    private void ResizeSharedTable()
    {
        var arena = GetNode<Control>("Arena");
        var input = GetNode<Control>("BoardInput").GetRect();
        var aspect = Math.Max(.5f, input.Size.X / Math.Max(1, arena.Size.Y));
        var playHeight = Math.Max(1, input.End.Y - arena.Position.Y);
        var handDepth = Math.Max(0, arena.Size.Y - playHeight);
        var renderToPlay = arena.Size.Y / playHeight;
        var outline = TableGeometry.Outline(_seats.Count);
        var minX = outline.Min(p => p.X); var maxX = outline.Max(p => p.X);
        var minZ = outline.Min(p => p.Y); var maxZ = outline.Max(p => p.Y);
        _cameraTargetBasis = Basis.FromEuler(new Vector3(-Mathf.Pi / 4, 0, 0));
        var cameraOutward = Vector3.Back;
        var verticalProjection = MathF.Sqrt(.5f);
        // Reserve screen-space HUD height, not a fixed world-space gap that shrinks on short windows.
        var seatHeight = _seatPanels.Values.Select(panel => panel.Size.Y).DefaultIfEmpty(56).Max();
        var hudBand = Math.Max(144, seatHeight * 2 + 32);
        // A viewer-relative triangle has a far vertex, not an opposing top-seat caption.
        // Keep the full near HUD reservation; do not apply this to explicit focus/interaction views.
        var ordinaryOverview = _focusedPlayer is null && _interactionCenter is null;
        var triangleOverview = _seats.Count == 3 && ordinaryOverview;
        var overviewTopClearance = triangleOverview ? 16 : hudBand * .5f;
        var overviewBottomClearance = hudBand * .5f;
        if (ordinaryOverview && _seats.Count >= 4)
        {
            // A taller near-seat role caption must not also reserve its height above the table.
            // Equatorial captions sit beside the table and do not consume a vertical end band.
            var farHeight = _seats.Where(s => s.Z < -.001f)
                .Select(s => _seatPanels.TryGetValue(s.Player, out var panel) ? panel.Size.Y : 56).DefaultIfEmpty(56).Max();
            var nearHeight = _seats.Where(s => s.Z > .001f)
                .Select(s => _seatPanels.TryGetValue(s.Player, out var panel) ? panel.Size.Y : 56).DefaultIfEmpty(56).Max();
            overviewTopClearance = Math.Max(72, farHeight + 16);
            overviewBottomClearance = Math.Max(72, nearHeight + 16);
        }
        if (ordinaryOverview) EditionOverviewClearance(ref overviewTopClearance, ref overviewBottomClearance);
        var usableHeight = Math.Max(1, playHeight - overviewTopClearance - overviewBottomClearance);
        var overview = Math.Max((maxZ - minZ) * verticalProjection * arena.Size.Y / usableHeight,
            (maxX - minX + 3.4f) / aspect);
        _cameraSize = overview;
        _cameraTarget = new Vector3((minX + maxX) * .5f, 24, 24 + (minZ + maxZ) * .5f);
        // Move the table into the asymmetric usable band instead of keeping the reclaimed
        // space half above and half below it. The render-behind-hand bias remains separate.
        if (ordinaryOverview)
            _cameraTarget.Z += (overviewBottomClearance - overviewTopClearance) * .5f * _cameraSize / Math.Max(1, arena.Size.Y) / verticalProjection;
        if (_focusedPlayer is { } id && _seats.FirstOrDefault(s => s.Player == id) is var seat && _seats.Any(s => s.Player == id))
        {
            // Frame the complete authored seat sector, not a fraction of the whole table.
            // A stable envelope includes full/tapped cards, side piles and anonymous hand backs;
            // its geometry never depends on hidden identities or current card counts.
            var radial = MathF.Sqrt(seat.X * seat.X + seat.Z * seat.Z);
            _cameraTargetBasis = Basis.FromEuler(new Vector3(-Mathf.Pi / 4, seat.Yaw, 0));
            cameraOutward = new Vector3(MathF.Sin(seat.Yaw), 0, MathF.Cos(seat.Yaw));
            var cameraRight = new System.Numerics.Vector2(MathF.Cos(seat.Yaw), -MathF.Sin(seat.Yaw));
            var radialAxis = new System.Numerics.Vector2(cameraOutward.X, cameraOutward.Z);
            var field = TableGeometry.BattlefieldOutline(_seats.Count)
                .Select(p => p + new System.Numerics.Vector2(0, radial));
            var docks = Enumerable.Range(0, 4).SelectMany(slot => {
                var p = TableGeometry.DockPosition(_seats.Count, slot);
                return new[] { p + new System.Numerics.Vector2(-.95f, -.95f), p + new System.Numerics.Vector2(.95f, -.95f),
                    p + new System.Numerics.Vector2(.95f, .95f), p + new System.Numerics.Vector2(-.95f, .95f) };
            });
            var hand = new[] { new System.Numerics.Vector2(-4, TableGeometry.Apothem(_seats.Count) - 2),
                new System.Numerics.Vector2(4, TableGeometry.Apothem(_seats.Count) - 2),
                new System.Numerics.Vector2(4, TableGeometry.Apothem(_seats.Count) + .2f),
                new System.Numerics.Vector2(-4, TableGeometry.Apothem(_seats.Count) + .2f) };
            var corners = field.Concat(docks).Concat(hand)
                .Select(p => TableGeometry.FromSeatLocal(System.Numerics.Vector2.Zero, p, seat.Yaw)).ToArray();
            var lowX = corners.Min(p => System.Numerics.Vector2.Dot(p, cameraRight));
            var highX = corners.Max(p => System.Numerics.Vector2.Dot(p, cameraRight));
            var lowZ = corners.Min(p => System.Numerics.Vector2.Dot(p, radialAxis));
            var highZ = corners.Max(p => System.Numerics.Vector2.Dot(p, radialAxis));
            var topClearance = Math.Max(80, FocusedSeatStripSize().Y + 16);
            const float bottomClearance = 24, sideClearance = 24;
            var focusHeight = Math.Max(1, playHeight - topClearance - bottomClearance);
            var focusWidth = Math.Max(1, input.Size.X - sideClearance * 2);
            _cameraSize = Math.Max(8 * renderToPlay, Math.Max((highZ - lowZ) * verticalProjection * arena.Size.Y / focusHeight,
                (highX - lowX) * arena.Size.Y / focusWidth));
            // Explicit closer inspection may crop outer docks. Its fixed public pivot
            // does not follow battlefield density, remembered cards or hand contents.
            var zoom = 1 + _seatZoomStep * .25f;
            // Keep manual travel inside a bounded fraction of the public sector envelope.
            _seatPanLimit = new Vector2(highX - lowX, highZ - lowZ) * ((1 - 1 / zoom) * .5f);
            _seatPan = _seatPan.Clamp(-_seatPanLimit, _seatPanLimit);
            _cameraSize /= zoom;
            // Bias the visible content below the persistent focused-player status bar.
            var verticalOffset = (topClearance - bottomClearance) * .5f * _cameraSize / Math.Max(1, arena.Size.Y);
            // Wide sectors are width-limited: place their spare vertical space above the field,
            // not between the player's battlefield and hand. Use only the stable public envelope.
            var spareHeight = Math.Max(0, focusHeight * _cameraSize / Math.Max(1, arena.Size.Y)
                - (highZ - lowZ) * verticalProjection);
            verticalOffset += spareHeight * .5f;
            var target = cameraRight * ((lowX + highX) * .5f) + radialAxis * ((lowZ + highZ) * .5f);
            target = System.Numerics.Vector2.Lerp(target, new System.Numerics.Vector2(seat.X, seat.Z), zoom - 1);
            target += cameraRight * _seatPan.X + radialAxis * _seatPan.Y;
            _cameraTarget = new Vector3(target.X, 24, target.Y)
                + cameraOutward * (24 - verticalOffset / verticalProjection);
        }
        if (_interactionCenter is { } center)
        {
            // Retain public world geometry, not an orthographic size tied to the previous viewport.
            var interactionSize = Math.Max(12, Math.Max(_interactionSpan.Y + 8, (_interactionSpan.X + 11) / aspect));
            _cameraSize = Math.Min(overview, interactionSize);
            // Interaction coordinates already have a world-space pivot; do not inherit triangle overview centering.
            _cameraTarget = new Vector3(center.X, 24, 24 + center.Z);
        }
        // Preserve the previous playable framing while extending the same projection
        // downwards behind the hand; this bias uses only public layout dimensions.
        _cameraTarget += cameraOutward * (handDepth * .5f * _cameraSize / Math.Max(1, arena.Size.Y) / verticalProjection);
        // Keep the view centred in the pickable region even after rotating to another seat.
        if (HasPriorityOverlay && GetNode<Control>("Rail").Visible)
            _cameraTarget += _cameraTargetBasis.X * ((arena.Size.X - input.Size.X) * .5f * _cameraSize / Math.Max(1, arena.Size.Y));
        // Recenter the compact apex ornament without changing card scale or focused views.
        if (triangleOverview && _presentation.PriorityTable) _cameraTarget.Z -= .9f;
        if (_world.ReducedMotion || !IsNodeReady())
        { _camera.Size = _cameraSize; _camera.Position = _cameraTarget; _camera.Basis = _cameraTargetBasis; }
        UpdateFocusedZoomControls();
        PositionSeats();
    }

    private void UpdateSharedCamera(double delta)
    {
        if (_view is null || !TableLayout.IsShared(_view)) return;
        UpdateSharedCameraFrame(delta);
        var currentBasis = _camera.Basis;
        if (!_cameraRotationInitialized || !_cameraRotationTarget.Equals(_cameraTargetBasis)
            || !_cameraRotationLast.Equals(currentBasis))
        {
            _cameraRotationInitialized = true;
            _cameraRotationStart = currentBasis.GetRotationQuaternion().Normalized();
            _cameraRotationTarget = _cameraTargetBasis;
            _cameraRotationAge = 0;
        }
        // Sample the same exponential response from a stable origin. Feeding a rounded
        // basis back every tiny frame can stall before the unchanged subpixel endpoint.
        if (!currentBasis.Equals(_cameraTargetBasis)) _cameraRotationAge += Math.Max(0, delta);
        var rotationAmount = _world.ReducedMotion ? 1 : 1 - Mathf.Exp(-8 * (float)_cameraRotationAge);
        var rotation = _cameraRotationStart
            .Slerp(_cameraTargetBasis.GetRotationQuaternion().Normalized(), rotationAmount).Normalized();
        var basis = new Basis(rotation);
        // Finish the invisible angular tail exactly, rather than re-normalizing a
        // nearly identical rotation forever. The axis-chord bound is subpixel at
        // supported table frames; larger movements keep the same smooth response.
        const float rotationEndpoint = .00001f;
        var rotationErrorSquared = Math.Max((basis.X - _cameraTargetBasis.X).LengthSquared(),
            Math.Max((basis.Y - _cameraTargetBasis.Y).LengthSquared(), (basis.Z - _cameraTargetBasis.Z).LengthSquared()));
        _camera.Basis = _world.ReducedMotion || rotationErrorSquared <= rotationEndpoint * rotationEndpoint
            ? _cameraTargetBasis : basis;
        _cameraRotationLast = _camera.Basis;
        _world.AlignCouncilNumbers(_cameraRotationLast.X);
        PositionSeats();
    }

    // An edition's own table can frame the shared overview closer and seat the plates at its rim (its game's Look folder).
    partial void EditionOverviewClearance(ref float top, ref float bottom);
    partial void EditionSeatReach(ref float reach, ref float gutterScale);

    private void PositionSeats()
    {
        _seatAnchors.Clear();
        var arena = GetNode<Control>("Arena");
        var playArea = GetNode<Control>("BoardInput").GetRect();
        var useSeatStrip = _focusedPlayer.HasValue || _interactionCenter.HasValue;
        var stripLeft = useSeatStrip ? playArea.GetCenter().X - FocusedSeatStripSize().X * .5f : 0;
        foreach (var seat in _seats)
        {
            var outward = new Vector3(seat.X, 0, seat.Z).Normalized();
            var reach = 4.8f; var gutterScale = 1f;
            if (!useSeatStrip) EditionSeatReach(ref reach, ref gutterScale);
            var edge = outward * (TableGeometry.Apothem(_seats.Count) + reach);
            var point = arena.Position + _camera.UnprojectPosition(edge);
            if (!_seatPanels.TryGetValue(seat.Player, out var panel)) continue;
            // Expanded status/target captions need a screen-space gutter from the table,
            // independent of camera zoom and without inspecting any hidden card contents.
            var projectedCenter = arena.Position + _camera.UnprojectPosition(Vector3.Zero);
            var direction = (point - projectedCenter).Normalized();
            var gutter = 8 + Math.Abs(direction.X) * panel.Size.X * .5f
                + Math.Abs(direction.Y) * Math.Max(0, panel.Size.Y - panel.CustomMinimumSize.Y) * .5f;
            point += direction * gutter * gutterScale;
            var position = point - panel.Size * .5f;
            if (_focusedPlayer is null && _interactionCenter is null)
            {
                var minimum = playArea.Position + Vector2.One * 2;
                var maximum = playArea.End - panel.Size - Vector2.One * 2;
                // A first layout or a very small viewport can be smaller than a HUD panel.
                maximum = new Vector2(Math.Max(minimum.X, maximum.X), Math.Max(minimum.Y, maximum.Y));
                position = position.Clamp(minimum, maximum);
            }
            if (useSeatStrip)
            {
                // Manual and automatic target framing must retain every public life/role caption.
                position = new Vector2(stripLeft, playArea.Position.Y + 8);
                stripLeft += panel.Size.X + FocusedSeatStripGap;
            }
            var button = (Button)panel;
            var pressed = !HasPendingPlayerTarget && _focusedPlayer == seat.Player;
            if (button.ButtonPressed != pressed) button.SetPressedNoSignal(pressed);
            panel.Position = position;
            panel.Visible = playArea.Encloses(panel.GetRect());
            _seatAnchors[seat.Player] = panel.GetRect().GetCenter();
        }
    }

    public void FocusPlayer(PlayerId player)
    {
        if (_view is null || !TableLayout.IsShared(_view) || !_seats.Any(s => s.Player == player)) return;
        _interactionCenter = null; _focusedPlayer = player; _seatZoomStep = 0; ResetSeatPan(); Preview(null);
        GetNode<Control>("Overview").Visible = true;
        ResizeSharedTable();
    }

    public void RestoreTableOverview()
    {
        _interactionCenter = null; _focusedPlayer = null; _seatZoomStep = 0; ResetSeatPan(); GetNode<Control>("Overview").Visible = false;
        UpdateFocusedZoomControls();
        if (_view is not null && TableLayout.IsShared(_view)) ResizeSharedTable();
    }
}
