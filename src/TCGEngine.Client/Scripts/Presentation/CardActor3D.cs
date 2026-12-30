// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class CardActor3D : Node3D
{
    public CardInstanceId CardId { get; private set; }
    private Vector3 _destination;
    private float _yaw;
    private bool _hover;
    private Vector3 _entryOrigin;
    private float _entryAge;
    public bool EntryMotionActive { get; private set; }
    private const float EntryDuration = .36f;
    private float _entryDuration = EntryDuration;
    private float _entryLift = 1f;
    private Node3D _pose = null!;
    public Transform3D CombatPose => _pose.Transform;
    public void SetCombatPose(Transform3D pose) => _pose.Transform = pose;

    /// <summary>The card is shown, lies in its own place and nothing carries it.</summary>
    public bool AtRest => _pose.Visible && !EntryMotionActive && _pose.Transform.IsEqualApprox(Transform3D.Identity);
    private bool _snap;
    private Vector3 _motionFrom, _motionTarget;
    private float _motionYawFrom, _motionAge;
    private bool _motionConfigured;
    private bool _modeConfigured;
    private CardView? _lastCard;
    private bool _lastRevealed;
    private Texture2D? _publicBackTexture;
    public int SurfaceRevision { get; private set; }
    private StandardMaterial3D _material = null!;
    private BoxMesh _body = null!;
    private PlaneMesh _plane = null!;
    private SubViewport _canvas = null!;
    private ViewportTexture? _canvasTexture;
    private CardFace _face = null!;
    internal CardFace FaceSurface => _face;
    internal MeshInstance3D FaceGeometry { get; private set; } = null!;
    public CardDisplayMode DisplayMode { get; private set; }
    public bool IsRevealed => _face.Revealed;
    public Vector2 Footprint => new(_body.Size.X, _body.Size.Z);
    public CardView? PresentedCard => _lastCard;

    /// <summary>
    /// A face-down card its owner may read: the table shows its back, a small sign on the back says so, and the reading
    /// view opens it. Null for any card the viewer may not read, and everywhere the table does not ask for it.
    /// </summary>
    public CardView? OwnerReadable => AllowOwnerRead && !_lastRevealed && _ownerCandidate is { Name.Length: > 0 } ? _ownerCandidate : null;
    private CardView? _ownerCandidate;
    private bool _allowOwnerRead;
    private MeshInstance3D? _ownerSign;
    public bool AllowOwnerRead { get => _allowOwnerRead; set { if (_allowOwnerRead == value) return; _allowOwnerRead = value; RefreshOwnerSign(); } }

    private Label3D? _counterBadge;

    /// <summary>On a duel table a card that carries counters shows their number on its face, a small gold figure with a dark edge.</summary>
    private void RefreshCounterBadge()
    {
        var total = AllowOwnerRead && _lastRevealed && _lastCard is { Counters.Count: > 0 } card ? card.Counters.Sum(counter => counter.Amount) : 0;
        if (total <= 0 || _pose is null) { if (_counterBadge is not null) _counterBadge.Visible = false; return; }
        if (_counterBadge is null)
        {
            _counterBadge = new Label3D { Name = "CounterBadge", FontSize = 64, PixelSize = .0034f, OutlineSize = 22, Modulate = new Color(1f, .86f, .42f), OutlineModulate = new Color(.06f, .04f, .03f),
                NoDepthTest = false, RotationDegrees = new Vector3(-90, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _counterBadge.Position = new Vector3(Footprint.X * .30f, FaceGeometry.Position.Y + .03f, Footprint.Y * .34f);
            _pose.AddChild(_counterBadge);
        }
        _counterBadge.Text = "×" + total.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _counterBadge.Visible = true;
    }

    private void RefreshOwnerSign()
    {
        RefreshCounterBadge();
        var wanted = OwnerReadable is not null && _pose is not null;
        if (!wanted) { if (_ownerSign is not null) _ownerSign.Visible = false; return; }
        if (_ownerSign is null)
        {
            var radius = Math.Max(.05f, Footprint.X * .075f);
            var gold = new StandardMaterial3D { AlbedoColor = new Color(.93f, .76f, .27f), EmissionEnabled = true, Emission = new Color(.8f, .58f, .12f), EmissionEnergyMultiplier = .7f, Roughness = .35f };
            var dark = new StandardMaterial3D { AlbedoColor = new Color(.08f, .06f, .05f), Roughness = .6f };
            _ownerSign = new MeshInstance3D { Name = "OwnerReadSign", Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = .008f, RadialSegments = 28, Rings = 1 }, MaterialOverride = gold, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _ownerSign.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = radius * .42f, BottomRadius = radius * .42f, Height = .009f, RadialSegments = 20, Rings = 1 }, MaterialOverride = dark, Position = new Vector3(0, .002f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _ownerSign.Position = new Vector3(Footprint.X / 2 - radius * 1.7f, FaceGeometry.Position.Y + .012f, -Footprint.Y / 2 + radius * 1.7f);
            _pose.AddChild(_ownerSign);
        }
        _ownerSign.Visible = true;
    }
    private const float HitSurfaceHeight = .08f;
    internal Vector3 LandingCenter => GetParent<Node3D>().ToGlobal(_destination + Vector3.Up * HitSurfaceHeight);
    public Vector3 VisibleFaceCenter => _pose.ToGlobal(new Vector3(0, HitSurfaceHeight, 0));
    public Vector3[] HitCorners
    {
        get
        {
            var corners = new Vector3[4]; CopyHitCorners(corners); return corners;
        }
    }

    internal void CopyHitCorners(Span<Vector3> destination)
    {
        if (destination.Length < 4) throw new ArgumentException("Four corner slots are required.", nameof(destination));
        var half = Footprint / 2; var pose = _pose.Transform;
        destination[0] = pose * new Vector3(-half.X, HitSurfaceHeight, -half.Y);
        destination[1] = pose * new Vector3(half.X, HitSurfaceHeight, -half.Y);
        destination[2] = pose * new Vector3(half.X, HitSurfaceHeight, half.Y);
        destination[3] = pose * new Vector3(-half.X, HitSurfaceHeight, half.Y);
    }

    public override void _Ready()
    {
        _pose = GetNode<Node3D>("Pose");
        var face = GetNode<MeshInstance3D>("Pose/Face");
        FaceGeometry = face;
        _material = (StandardMaterial3D)face.Mesh.SurfaceGetMaterial(0).Duplicate();
        face.MaterialOverride = _material;
        _body = (BoxMesh)GetNode<MeshInstance3D>("Pose/Body").Mesh.Duplicate();
        GetNode<MeshInstance3D>("Pose/Body").Mesh = _body;
        _plane = (PlaneMesh)face.Mesh.Duplicate(); face.Mesh = _plane;
        _canvas = GetNode<SubViewport>("Canvas");
        _face = GetNode<CardFace>("Canvas/Surface");
        _face.SurfaceChanged += RefreshSurface;
        _face.HoloChanged += SyncHolo;
        _canvasTexture = _canvas.GetTexture();
        _material.AlbedoTexture = _canvasTexture;
        SetDisplayMode(CardDisplayMode.Compact);
    }

    public void SetCard(CardRefView reference, CardView? card, MatchPresentationProfile? presentation = null)
    {
        var backChanged = _face.SetBackPresentation(presentation ?? MatchPresentationProfile.Default);
        CardId = reference.Id;
        var visibleCard = reference.Revealed ? card : null;
        var revealed = reference.Revealed && visibleCard is not null;
        if (!revealed) { SetCombatPose(Transform3D.Identity); CancelEntryMotion(); }
        var sameAppearance = _lastRevealed == revealed && CardAppearance.Same(_lastCard, visibleCard);
        // Geometry/controller metadata must stay current even when no face pixels changed.
        _lastCard = visibleCard; _lastRevealed = revealed;
        _ownerCandidate = reference.Revealed ? null : card;
        RefreshOwnerSign();
        BindFaceTexture();
        if (sameAppearance)
        {
            _holoPlaced = true;
            if (backChanged) RefreshSurface();
            return;
        }
        _face.SetCard(visibleCard, revealed);
        SyncHolo();
        RefreshSurface();
    }

    public void SetHighlight(bool playable, bool selected, bool targetable)
    {
        if (_face.Playable == playable && _face.Selected == selected && _face.Targetable == targetable) return;
        _face.Playable = playable; _face.Selected = selected; _face.Targetable = targetable;
        RefreshSurface();
    }

    // Borrow an already validated room texture. The room asset owner controls its lifetime.
    public void SetPublicBackTexture(Texture2D? texture)
    {
        if (ReferenceEquals(_publicBackTexture, texture)) return;
        _publicBackTexture = texture;
        BindFaceTexture();
    }

    private void BindFaceTexture() =>
        _material.AlbedoTexture = !_lastRevealed && _publicBackTexture is not null ? _publicBackTexture : _canvasTexture;

    public void SetDisplayMode(CardDisplayMode mode)
    {
        if (_modeConfigured && DisplayMode == mode) return;
        _modeConfigured = true;
        DisplayMode = mode;
        var height = mode == CardDisplayMode.Compact ? 1.3f : 1.82f;
        _body.Size = new Vector3(1.3f, .09f, height);
        GetNode<Node3D>("Pose/Shell").Scale = new Vector3(1, 1, height / 1.82f);
        _plane.Size = new Vector2(1.245f, height - .055f);
        _face.SetDisplayMode(mode);
        SizeSurface();
        RefreshSurface();
    }

    /// <summary>Tells the face that its body lies a quarter turn clockwise, see <see cref="CardFace.Turned"/>.</summary>
    public void SetTurned(bool turned) => _face.Turned = turned;

    /// <summary>Tells the face how many cards lie under it, for the sign on the table (<see cref="CardFace.UnderCount"/>).</summary>
    public void SetUnder(int count) => _face.UnderCount = count;

    private float _surfaceDensity = 1;

    /// <summary>
    /// Pixels of the card's surface per pixel of its design size, for a table that shows it larger or smaller than drawn.
    /// Rounded to quarters, so a slowly changing lens does not redraw every card.
    /// </summary>
    public void SetSurfaceDensity(float density)
    {
        density = Mathf.Clamp(Mathf.Ceil(density * 4) / 4, .75f, 3);
        if (_surfaceDensity == density) return;
        _surfaceDensity = density;
        SizeSurface(); RefreshSurface();
    }

    private void SizeSurface()
    {
        var size = _face.RenderSize;
        _canvas.Size = new Vector2I(Mathf.RoundToInt(size.X * _surfaceDensity), Mathf.RoundToInt(size.Y * _surfaceDensity));
        _canvas.Size2DOverride = new Vector2I((int)size.X, (int)size.Y);
        _canvas.Size2DOverrideStretch = true;
    }

    private void RefreshSurface()
    {
        SurfaceRevision++;
        _face.QueueRedraw();
        // Render only on a data/highlight/mode change, never once per frame per permanent.
        _canvas.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    // Root position/yaw are actor-owned. Relayout changes Scale before calling MoveTo.
    public void MoveTo(Vector3 position, float yaw, bool immediate = false)
    {
        var changed = _destination != position || _yaw != yaw || _snap != immediate;
        _destination = position; _yaw = yaw; _snap = immediate;
        ArriveHolo(immediate);
        if (immediate) { CancelEntryMotion(); Position = position; Rotation = new Vector3(0, yaw, 0); }
        if (changed || !IsProcessing() && !Position.IsEqualApprox(MotionTarget())) WakeMotion();
    }

    public void BeginEntryMotion() => BeginEntryMotion(MatchPresentationProfile.Default);

    internal void BeginEntryMotion(MatchPresentationProfile presentation)
    {
        if (_snap || !IsRevealed || PresentedCard is null || EntryMotionActive) return;
        var duel = presentation.IsDuel;
        var speed = presentation == MatchPresentationProfile.Speed;
        _entryDuration = speed ? .18f : duel ? .30f : EntryDuration;
        _entryLift = speed ? .25f : duel ? .45f : 1f;
        if (duel) Rotation = new Vector3(0, _yaw, 0);
        // A public arrival cue has no trusted hidden-hand origin. Stage a short approach
        // near its confirmed destination instead of spending the animation behind the hand UI.
        // Duel slots receive a short local lift, never a path inferred from a private hand.
        var approach = duel ? Vector3.Zero : new Vector3(Position.X - _destination.X, 0, Position.Z - _destination.Z);
        if (approach.LengthSquared() > 4) approach = approach.Normalized() * 2;
        _entryOrigin = _destination + approach;
        Position = _entryOrigin; _entryAge = 0; EntryMotionActive = true;
        GlintHolo();
        WakeMotion();
    }

    /// <summary>
    /// Leaves the place empty while the card is still on its way there on screen. The body keeps its place and its hit
    /// area, so a click on it already counts; landing gives it the short settle of an arrival.
    /// </summary>
    public void SetInFlight(bool inFlight)
    {
        if (_pose.Visible == !inFlight) return;
        _pose.Visible = !inFlight;
        if (inFlight) { CancelEntryMotion(); Position = _destination; WakeMotion(); }
        else GlintHolo();
    }

    public void CancelEntryMotion()
    {
        if (!EntryMotionActive) return;
        EntryMotionActive = false; _entryAge = 0;
        Position = _destination;
        Rotation = new Vector3(0, _yaw, 0);
        WakeMotion();
    }

    public void SetHovered(bool hovered)
    {
        if (_hover == hovered) return;
        _hover = hovered; WakeMotion();
    }

    private void WakeMotion()
    {
        _motionConfigured = false;
        // A snap-mode change or cancelled entry may already have placed the body exactly.
        // Do not spend an interpolation interval on a no-op; a live arrival still needs its lift.
        var atRest = !EntryMotionActive && Position == MotionTarget() && Rotation == new Vector3(0, _yaw, 0);
        SetProcess(!atRest);
    }

    private Vector3 MotionTarget() => _destination + Vector3.Up * HoverHeight();

    private float HoverHeight()
    {
        if (!_hover) return 0;
        // Keep the existing dense-card lift proportional to its actual world footprint.
        var basis = IsInsideTree() ? GlobalBasis : Basis;
        return .34f * Mathf.Min(1f, Mathf.Min(basis.X.Length(), basis.Z.Length()));
    }

    public override void _Process(double delta)
    {
        var hoverHeight = HoverHeight();
        if (EntryMotionActive)
        {
            _entryAge += Mathf.Max(0, (float)delta);
            var progress = Mathf.Clamp(_entryAge / _entryDuration, 0, 1);
            // Reach the slot before a small, vertical-only settle. Pitch follows
            // clearance, so the leading edge levels out before contact. Keep the
            // combat child independent and the actual hit transform on the root.
            var flight = Mathf.Min(progress / .8f, 1);
            var settle = Mathf.Max(0, (progress - .8f) * 5);
            var travel = flight * flight * (3 - 2 * flight);
            var arc = 2 * flight * (1 - flight) * _entryLift;
            var rebound = .035f * _entryLift * Mathf.Pow(Mathf.Sin(Mathf.Pi * settle), 2);
            Position = _entryOrigin.Lerp(_destination, travel) + Vector3.Up * (arc + rebound + hoverHeight);
            var yaw = Mathf.LerpAngle(Rotation.Y, _yaw, 1 - Mathf.Exp(-12 * (float)delta));
            Rotation = new Vector3(.20f * arc * (1 - 1.5f * flight), yaw, 0);
            if (progress >= 1)
            {
                Position = _destination + Vector3.Up * hoverHeight;
                EntryMotionActive = false; Rotation = new Vector3(0, _yaw, 0);
                _motionConfigured = false; SetProcess(false);
            }
            return;
        }
        var target = _destination + Vector3.Up * hoverHeight;
        if (!_motionConfigured || !_motionTarget.IsEqualApprox(target))
        {
            _motionFrom = Position; _motionYawFrom = Rotation.Y;
            _motionTarget = target; _motionAge = 0; _motionConfigured = true;
        }
        // Interpolate from a stable source: repeated rounded transform feedback can stall
        // before the endpoint at high frame rates. Idle cards need no process callback.
        _motionAge += Mathf.Max(0, (float)delta);
        var alpha = _snap ? 1 : 1 - Mathf.Exp(-12 * _motionAge);
        if (alpha >= .99999f)
        {
            Position = target; Rotation = new Vector3(0, _yaw, 0);
            _motionConfigured = false; SetProcess(false);
            return;
        }
        Position = _motionFrom.Lerp(target, alpha);
        Rotation = new Vector3(0, Mathf.LerpAngle(_motionYawFrom, _yaw, alpha), 0);
    }

    public override void _ExitTree()
    {
        if (_face is not null)
        {
            _face.SurfaceChanged -= RefreshSurface;
            _face.HoloChanged -= SyncHolo;
        }
        ReleaseHolo();
        _material?.Dispose(); _body?.Dispose(); _plane?.Dispose();
        // This actor owns the canvas wrapper, but only borrows the room's public back texture.
        _canvasTexture?.Dispose(); _canvasTexture = null;
    }
}
