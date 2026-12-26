// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Stable card controls; server snapshots retarget positions, not a new scene per packet.</summary>
public partial class HandController : Control
{
    private readonly Dictionary<CardInstanceId, CardFace> _faces = new();
    private readonly Dictionary<CardInstanceId, (Vector2 Position, float Angle)> _poses = new();
    private readonly Dictionary<CardInstanceId, Transform2D> _restHitInverses = new();
    private readonly List<CardInstanceId> _order = new();
    private CardInstanceId? _hover, _pressed;
    private Vector2 _pressAt;
    private Vector2? _pointer;
    private Vector2 Pointer => _pointer ?? GetLocalMousePosition();
    private bool _dragging;
    private PlayerId? _viewer;
    public bool ReducedMotion
    {
        get => _reducedMotion;
        set { if (_reducedMotion == value) return; _reducedMotion = value; if (_glowEnabled) QueueRedraw(); }
    }
    private bool _reducedMotion;
    private readonly Dictionary<CardInstanceId, float> _deals = new();
    private bool _interactionBlocked;
    private bool _windowFocused = true, _applicationFocused = true;
    private bool InteractionBlocked => _interactionBlocked || !_windowFocused || !_applicationFocused || !IsVisibleInTree();
    public void SetInteractionBlocked(bool blocked)
    {
        // Presence refreshes are not cancellations when the effective UI gate did not change.
        if (_interactionBlocked == blocked) return;
        _interactionBlocked = blocked; _pressed = null; _dragging = false; _hover = null; _pointer = null;
        _keyboardInspecting = false;
        Preview?.Invoke(null); LayoutCards();
        // Same reason as for window focus: hidden while blocked, wanted again the moment the block ends.
        if (_glowEnabled) QueueRedraw();
    }
    public event Action<CardInstanceId>? Chosen;
    public event Action<CardView?>? Preview;
    public int CardCount => _faces.Count;
    public IEnumerable<CardInstanceId> CardIds => _faces.Keys;

    /// <summary>What the face of a held card currently signals; <see cref="GlowState.None"/> for anything else.</summary>
    public GlowState GlowOf(CardInstanceId id) => !_faces.TryGetValue(id, out var face) ? GlowState.None
        : face.Selected ? GlowState.Selected : face.Targetable ? GlowState.Target
        : face.Playable ? GlowState.Actionable : GlowState.None;
    private CardInstanceId? _raised;

    /// <summary>
    /// Keeps one held card lifted while its round buttons are open, whether or not the pointer rests on it.
    /// </summary>
    /// <remarks>
    /// Without this the card would drop as soon as the pointer left it for the buttons, and the buttons
    /// anchored to it would slide away from the very click that was aimed at them. Display only: the hit
    /// corridor stays the resting fan.
    /// </remarks>
    public void SetRaised(CardInstanceId? id)
    {
        if (id is { } wanted && !_faces.ContainsKey(wanted)) id = null;
        if (_raised == id) return;
        _raised = id; LayoutCards();
    }
    private bool _glowEnabled;
    private bool _glowing;
    private double _glowTime;
    private readonly Vector2[] _glowLoop = new Vector2[6];
    private int _glowGeometry;
    /// <summary>Whether the last draw lit at least one card; read by checks, never by gameplay.</summary>
    public bool GlowDrawn => _glowing;
    /// <summary>Table mode lights clickable hand cards; the classic list keeps the plain frame.</summary>
    public bool GlowEnabled
    {
        get => _glowEnabled;
        set { if (_glowEnabled == value) return; _glowEnabled = value; _glowing = false; QueueRedraw(); }
    }

    /// <summary>The current screen bounds of one of the viewer's own hand cards, lifted or not.</summary>
    public bool TryGetFaceRect(CardInstanceId id, out Rect2 rect)
    {
        rect = default;
        if (!_faces.TryGetValue(id, out var face) || !face.IsVisibleInTree()) return false;
        // Called every frame while this card's buttons are open: four points, no array.
        var transform = face.GetGlobalTransform();
        var a = transform * Vector2.Zero; var b = transform * new Vector2(face.Size.X, 0);
        var c = transform * face.Size; var d = transform * new Vector2(0, face.Size.Y);
        var low = a.Min(b).Min(c).Min(d); var high = a.Max(b).Max(c).Max(d);
        rect = new Rect2(low, high - low);
        return true;
    }

    /// <summary>Where one of the viewer's own cards rests in the fan, whether or not it is lifted or still arriving.</summary>
    public bool TryGetRestRect(CardInstanceId id, out Rect2 rect)
    {
        rect = default;
        if (!_restHitInverses.TryGetValue(id, out var inverse) || !IsVisibleInTree()) return false;
        var rest = GetGlobalTransform() * inverse.AffineInverse();
        var size = CardFace.FaceSize * rest.Scale;
        rect = new Rect2(rest * (CardFace.FaceSize / 2) - size / 2, size);
        return true;
    }

    /// <summary>Keeps a card's place in the fan free while the card is still on its way from the deck on screen.</summary>
    public void SetInFlight(CardInstanceId id, bool inFlight)
    {
        if (!_faces.TryGetValue(id, out var face)) return;
        face.Modulate = inFlight ? Colors.Transparent : Colors.White;
        if (!inFlight || !_poses.TryGetValue(id, out var pose)) { if (_glowEnabled) QueueRedraw(); return; }
        _deals.Remove(id); face.Position = pose.Position; face.Rotation = pose.Angle;
    }

    /// <summary>Presentation flags for the existing faces only; no card gains an identity here.</summary>
    public void SetTableHighlights(IReadOnlySet<CardInstanceId> actionable, IReadOnlySet<CardInstanceId> selected,
        IReadOnlySet<CardInstanceId> targets)
    {
        foreach (var (id, face) in _faces)
        {
            var disclosed = face.Revealed && face.Card?.Id == id;
            var playable = disclosed && actionable.Contains(id);
            var chosen = disclosed && selected.Contains(id);
            var target = disclosed && targets.Contains(id);
            if (face.Playable == playable && face.Selected == chosen && face.Targetable == target) continue;
            face.Playable = playable; face.Selected = chosen; face.Targetable = target;
            face.QueueRedraw();
        }
        QueueRedraw();
    }

    /// <summary>
    /// Gives every face the frame a fresh view gives it, after table mode marked the hand its own way.
    /// </summary>
    /// <remarks>Same source as <see cref="Apply"/>: the offers of the given view, nothing remembered.</remarks>
    public void RestoreViewHighlights(PlayerView view)
    {
        var actionable = ActionSelection.ForCards(view, _faces.Keys);
        foreach (var (id, face) in _faces)
        {
            var playable = actionable.Contains(id);
            if (face.Playable == playable && !face.Selected && !face.Targetable) continue;
            face.Playable = playable; face.Selected = false; face.Targetable = false;
            face.QueueRedraw();
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        _glowing = false;
        if (!_glowEnabled || InteractionBlocked) return;
        var pulse = TableGlow.Pulse(_glowTime, ReducedMotion);
        Span<Vector2> corners = stackalloc Vector2[4];
        foreach (var id in _order)
        {
            var face = _faces[id];
            var state = face.Selected ? GlowState.Selected : face.Targetable ? GlowState.Target
                : face.Playable ? GlowState.Actionable : GlowState.None;
            if (state == GlowState.None || face.Modulate.A <= 0) continue;
            _glowing = true;
            var transform = face.GetTransform();
            corners[0] = transform * Vector2.Zero; corners[1] = transform * new Vector2(face.Size.X, 0);
            corners[2] = transform * face.Size; corners[3] = transform * new Vector2(0, face.Size.Y);
            // The draw call copies the points, so one buffer serves every card.
            TableGlow.CloseLoop(corners, _glowLoop);
            TableGlow.DrawLoop(this, _glowLoop, state, pulse, _glowWeight);
        }
    }
    /// <summary>How far a card the player reaches for rises above its place in the fan.</summary>
    public float Lift => 46 + _restDrop;

    /// <summary>Where the card being dragged is on screen, or null when none is.</summary>
    public Rect2? DraggedRect => _dragging && _pressed is { } id && TryGetFaceRect(id, out var rect) ? rect : null;

    /// <summary>How strong the light around a playable card is; 1 is the thin line of the other tables.</summary>
    public float GlowWeight
    {
        get => _glowWeight;
        set { if (_glowWeight == value) return; _glowWeight = value; QueueRedraw(); }
    }
    private float _glowWeight = 1;
    public bool HasActiveGesture => _pressed.HasValue || _dragging;
    public CardView? CardUnderPointer(Vector2 viewportPosition)
    {
        if (InteractionBlocked || !IsVisibleInTree()) return null;
        var id = Pick(GetGlobalTransformWithCanvas().AffineInverse() * viewportPosition);
        return id is { } value && _faces[value].Revealed ? _faces[value].Card : null;
    }

    public override void _Ready()
    {
        // A hand can enter an already inactive window without receiving its earlier focus-out notification.
        _windowFocused = GetWindow().HasFocus();
        MouseFilter = MouseFilterEnum.Stop; Resized += ResizeCards; FocusExited += CancelKeyboardInspection;
    }

    public override void _Notification(int what)
    {
        // The light is not drawn while the hand is blocked, and a resting hand does not redraw by itself:
        // ask for it when the window or the application is back.
        if (what == NotificationWMWindowFocusIn) { _windowFocused = true; _pointer = null; if (_glowEnabled) QueueRedraw(); return; }
        if (what == NotificationApplicationFocusIn) { _applicationFocused = true; _pointer = null; if (_glowEnabled) QueueRedraw(); return; }
        if (what == NotificationWMWindowFocusOut) _windowFocused = false;
        else if (what == NotificationApplicationFocusOut) _applicationFocused = false;
        else if (what != NotificationExitTree
            && (what != NotificationVisibilityChanged || IsVisibleInTree())) return;
        // Returning focus or visibility must not let a late release resume an old gesture.
        _pressed = null; _dragging = false; _hover = null; _pointer = null;
        _keyboardInspecting = false;
        Preview?.Invoke(null); LayoutCards();
    }

    private void ResizeCards()
    {
        LayoutCards();
        _deals.Clear();
        // A narrower corridor invalidates the old tween path, not an active drag gesture.
        foreach (var (id, pose) in _poses)
        {
            if (_dragging && _pressed == id) continue;
            _faces[id].Position = pose.Position;
            _faces[id].Rotation = pose.Angle;
        }
    }

    public void Apply(PlayerView view)
    {
        var known = view.AllKnownCards.DistinctBy(c => c.Id).ToDictionary(c => c.Id);
        var refs = view.Zones.Where(z => z.Zone.Kind == ZoneKind.Hand && z.Zone.Owner == view.Viewer).SelectMany(z => z.Cards).ToArray();
        var actionable = ActionSelection.ForCards(view, refs.Select(r => r.Id));
        var animateDeal = !ReducedMotion && _viewer == view.Viewer && _order.Count > 0;
        if (!animateDeal) _deals.Clear();
        // Snapshots retarget visuals, not the player's gesture. Losing authorization cancels it.
        if (_viewer != view.Viewer || (_pressed is { } pressed &&
            !refs.Any(r => r.Id == pressed && r.Revealed && known.ContainsKey(r.Id))))
        { _pressed = null; _dragging = false; }
        _viewer = view.Viewer;
        var ids = refs.Select(r => r.Id).ToHashSet();
        foreach (var id in _faces.Keys.Where(id => !ids.Contains(id)).ToArray())
        {
            _faces[id].QueueFree(); _faces.Remove(id); _poses.Remove(id); _restHitInverses.Remove(id); _deals.Remove(id);
        }
        var incoming = new List<CardInstanceId>();
        _order.Clear();
        foreach (var reference in refs)
        {
            if (!_faces.TryGetValue(reference.Id, out var face))
            {
                face = new CardFace(); AddChild(face); _faces.Add(reference.Id, face);
                incoming.Add(reference.Id);
            }
            known.TryGetValue(reference.Id, out var card);
            face.SetCard(card, reference.Revealed);
            // A fresh view retires local selection; MatchScreen reapplies only retained current decision intent.
            face.Selected = false;
            face.Playable = actionable.Contains(reference.Id);
            face.QueueRedraw(); _order.Add(reference.Id);
        }
        if (_hover.HasValue && !ids.Contains(_hover.Value)) _hover = null;
        if (_raised.HasValue && !ids.Contains(_raised.Value)) _raised = null;
        if (_keyboardInspecting && (_hover is null || _faces[_hover.Value].Card is null))
        { _keyboardInspecting = false; _hover = null; }
        // MatchScreen clears its preview before applying a view. Republish authorized current
        // details even when the pointer has not moved; SetCard already discards hidden identity.
        Preview?.Invoke(_hover is { } hover && _faces.TryGetValue(hover, out var hovered) ? hovered.Card : null);
        LayoutCards();
        // Arrivals start in their own fan slot, never on top of the action rail.
        foreach (var id in incoming)
        {
            var pose = _poses[id];
            if (animateDeal) _deals[id] = 0;
            _faces[id].Position = pose.Position + new Vector2(0, ReducedMotion ? 0 : animateDeal ? 32 : 12);
            _faces[id].Rotation = pose.Angle;
        }
    }

    /// <summary>The size of a held card at every table that does not ask for another.</summary>
    public const float DefaultScale = .70f;
    private float _restDrop, _scale = DefaultScale;

    /// <summary>
    /// Lets the fan rest <paramref name="drop"/> pixels lower, partly below the screen, with cards of the given size. A card
    /// the player reaches for still comes up whole, and the strip between the cards belongs to the table behind it.
    /// </summary>
    public void SetRest(float drop, float scale)
    {
        if (_restDrop == drop && _scale == scale) return;
        OffsetTop += drop - _restDrop;
        _restDrop = drop; _scale = scale; ResizeCards();
    }

    public override bool _HasPoint(Vector2 point) =>
        _restDrop == 0 ? new Rect2(Vector2.Zero, Size).HasPoint(point) : Pick(point) is not null;

    private void LayoutCards()
    {
        if (_order.Count == 0) return;
        var scale = _scale;
        // Reserve horizontal clearance for the rotated top corners, including dense hands.
        var step = HandFan.Step(Size.X, _order.Count, scale);
        var start = (Size.X - (step * (_order.Count - 1) + 240 * scale)) / 2;
        for (var i = 0; i < _order.Count; i++)
        {
            var id = _order[i];
            var position = new Vector2(start + i * step, HandFan.Sink(i, _order.Count)) - new Vector2(120, 336) * (1 - scale);
            var angle = HandFan.Angle(i, _order.Count);
            // Hover is a visual lift, not a moving hit corridor over adjacent authorized cards.
            var rest = new Transform2D(angle, Vector2.Zero);
            rest.X *= scale; rest.Y *= scale;
            rest.Origin = position + new Vector2(120, 336) - rest * new Vector2(120, 336);
            _restHitInverses[id] = rest.AffineInverse();
            if (_hover == id || _raised == id) { position.Y -= Lift; angle = 0; }
            _poses[id] = (position, angle);
            if (ReducedMotion) { _faces[id].Position = position; _faces[id].Rotation = angle; }
            _faces[id].Scale = Vector2.One * scale;
            _faces[id].PivotOffset = new Vector2(120, 336);
            _faces[id].ZIndex = _hover == id ? 90 : _raised == id ? 85 : i % 80;
            // What the next card leaves visible; a card the player reaches for comes up whole.
            _faces[id].SetFan(_hover == id || _raised == id ? null : (Size.X, _order.Count, scale, i));
        }
    }

    private CardInstanceId? Pick(Vector2 point)
    {
        for (var i = _order.Count - 1; i >= 0; i--)
        {
            var id = _order[i];
            if (_restHitInverses.TryGetValue(id, out var inverse)
                && new Rect2(Vector2.Zero, _faces[id].Size).HasPoint(inverse * point)) return id;
        }
        // The raised portion remains usable outside the resting fan, including drag starts.
        if (_hover is { } hover && _faces.TryGetValue(hover, out var current) && Hit(current, point)) return hover;
        return null;
    }

    private static bool Hit(CardFace face, Vector2 point) => new Rect2(Vector2.Zero, face.Size).HasPoint(face.GetTransform().AffineInverse() * point);

    public override void _GuiInput(InputEvent @event)
    {
        if (InteractionBlocked) return;
        if (InspectKeyboard(@event)) return;
        var position = Pointer;
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            if (button.Pressed) { _pressed = Pick(position); _pressAt = position; _dragging = false; }
            else Release(position);
            AcceptEvent();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (InteractionBlocked) return;
        if (@event is InputEventMouse mouse)
        {
            _keyboardInspecting = false;
            _pointer = GetGlobalTransformWithCanvas().AffineInverse() * mouse.Position;
            // Input may contain both a move and its release before the next rendered frame.
            if (_pressed.HasValue && Pointer.DistanceTo(_pressAt) > 8) _dragging = true;
        }
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } && _pressed.HasValue)
            Release(Pointer);
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape } ||
            @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        { _pressed = null; _dragging = false; CancelKeyboardInspection(); LayoutCards(); }
    }

    private void Release(Vector2 position)
    {
        var id = _pressed; _pressed = null;
        // A choice made by dropping a dragged card says so while it is handled (a stage sends the place it hit).
        ReleasingDrag = _dragging;
        try { if (id.HasValue && ((!_dragging && Pick(position) == id) || (_dragging && position.Y < 0))) Chosen?.Invoke(id.Value); }
        finally { ReleasingDrag = false; }
        _dragging = false; LayoutCards();
    }

    /// <summary>True only while <see cref="Chosen"/> runs for a card that was dragged out of the hand and dropped.</summary>
    public bool ReleasingDrag { get; private set; }

    public override void _Process(double delta)
    {
        var mouse = Pointer;
        if (_pressed.HasValue && mouse.DistanceTo(_pressAt) > 8) _dragging = true;
        var hovered = InteractionBlocked ? null : _dragging ? _pressed : _keyboardInspecting ? _hover : Pick(mouse);
        if (hovered != _hover)
        {
            _hover = hovered; LayoutCards();
            Preview?.Invoke(hovered.HasValue ? _faces[hovered.Value].Card : null);
        }
        var a = ReducedMotion ? 1 : 1 - Mathf.Exp(-18 * (float)delta);
        foreach (var (id, face) in _faces)
        {
            if (!_poses.TryGetValue(id, out var pose)) continue;
            var destination = _dragging && _pressed == id ? mouse - new Vector2(82, 110) : pose.Position;
            // Animate only within the card's own slot. Picking still uses its final rest transform.
            if (_deals.TryGetValue(id, out var age))
            {
                float t = Math.Min(1, age + (float)delta / .30f);
                if (ReducedMotion || _pressed == id || _hover == id || _raised == id || t >= 1) _deals.Remove(id);
                else
                {
                    _deals[id] = t;
                    float arc = Mathf.Sin(Mathf.Pi*t);
                    face.Position = destination + new Vector2(arc*5, 32*(1-t)*(1-t)-10*arc);
                    face.Rotation = pose.Angle + .04f*arc;
                    continue;
                }
            }
            face.Position = face.Position.Lerp(destination, a);
            face.Rotation = Mathf.LerpAngle(face.Rotation, _dragging && _pressed == id ? 0 : pose.Angle, a);
        }
        // The light follows cards that are still settling; an unlit hand costs no redraw. With reduced motion the light
        // does not pulse, so a resting hand is redrawn only when a lit card actually moved, not every frame.
        if (_glowEnabled && _glowing)
        {
            _glowTime += delta;
            if (!ReducedMotion || GlowGeometryChanged()) QueueRedraw();
        }
    }

    /// <summary>Whether a card's place, turn or size differs from the last frame that drew the light.</summary>
    private bool GlowGeometryChanged()
    {
        var hash = new HashCode();
        foreach (var id in _order)
        {
            var face = _faces[id];
            hash.Add(face.Position); hash.Add(face.Rotation); hash.Add(face.Size);
        }
        var geometry = hash.ToHashCode();
        if (geometry == _glowGeometry) return false;
        _glowGeometry = geometry;
        return true;
    }
}
