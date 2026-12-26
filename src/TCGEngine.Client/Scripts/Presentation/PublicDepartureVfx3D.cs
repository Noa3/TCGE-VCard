// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Identity-free ground marks for authorized public board departures, never destruction inference.</summary>
public partial class PublicDepartureVfx3D : Node3D
{
    private const float PlaneDiameter = 2.5f;
    private sealed class Pulse
    {
        public required MeshInstance3D Mesh;
        public required ShaderMaterial Material;
        public BoardDepartureCue? Cue;
        public float Age, Duration;
    }
    private readonly List<Pulse> _pool = new();
    private IReadOnlyDictionary<CardInstanceId, CardActor3D>? _obstacles;
    private PlaneMesh _plane = null!;
    private static Shader? _shader;
    private static int _users;
    private bool _lease, _reduced;
    private int _quality = 1;
    public int ActiveCount => _pool.Count(pulse => pulse.Cue is not null);
    public int VisibleCount => _pool.Count(pulse => pulse.Cue is not null && pulse.Mesh.IsVisibleInTree());
    public int PoolSize => _pool.Count;
    public int TotalStarted { get; private set; }
    public IReadOnlyList<BoardDepartureCue> ActiveCues => _pool.Where(pulse => pulse.Cue is not null)
        .Select(pulse => pulse.Cue.GetValueOrDefault()).ToArray();
    public int Limit => _reduced || _quality == 0 ? 0 : _quality == 1 ? 4 : 8;

    public override void _Ready()
    {
        _shader ??= GD.Load<Shader>("res://Shaders/public-departure.gdshader");
        _users++; _lease = true;
        _plane = new PlaneMesh { Size = Vector2.One * PlaneDiameter };
        SetProcess(false);
    }

    private static bool Live(CardActor3D actor) => IsInstanceValid(actor) && !actor.IsQueuedForDeletion()
        && actor.IsInsideTree() && actor.IsVisibleInTree();

    public static Transform3D? Capture(CardActor3D actor)
    {
        if (!Live(actor) || !actor.IsRevealed || actor.PresentedCard is null) return null;
        var basis = actor.GlobalBasis;
        var shortEdge = Math.Min(actor.Footprint.X * basis.X.Length(), actor.Footprint.Y * basis.Z.Length());
        if (!float.IsFinite(shortEdge) || shortEdge <= 0 || Mathf.IsZeroApprox(basis.Determinant())) return null;
        // The complete mesh, including transparent shader margins, stays within the source's
        // central half-width. Neighbour clearance still protects every live/anonymous card.
        var markerBasis = basis.Orthonormalized().Scaled(Vector3.One * (shortEdge * .5f / PlaneDiameter));
        return new Transform3D(markerBasis, actor.ToGlobal(actor.CombatPose.Origin));
    }

    public void SetPreferences(int quality, bool reduced)
    {
        _quality = Math.Clamp(quality, 0, 2); _reduced = reduced;
        foreach (var pulse in _pool.Where(pulse => pulse.Cue is not null).Skip(Limit)) Stop(pulse);
        UpdateVisibility(); SetProcess(ActiveCount > 0);
    }

    public void Apply(PublicPresentationDelta delta, IReadOnlyDictionary<CardInstanceId, Transform3D> positions,
        IReadOnlyDictionary<CardInstanceId, CardActor3D> actors, MatchPresentationProfile profile)
    {
        if (delta.IsBaseline || Limit == 0) { Clear(); return; }
        bool Authorized(BoardDepartureCue cue) => delta.PublicPileMembership.TryGetValue(cue.Destination, out var ids) && ids.Contains(cue.Card);
        foreach (var pulse in _pool)
            if (pulse.Cue is { } cue && !Authorized(cue)) Stop(pulse);
        foreach (var cue in delta.PublicBoardDepartures.Take(Limit))
        {
            if (!Authorized(cue) || !positions.TryGetValue(cue.Card, out var pose)
                || _pool.Any(pulse => pulse.Cue == cue) || ActiveCount >= Limit) continue;
            var pulse = _pool.FirstOrDefault(pulse => pulse.Cue is null);
            if (pulse is null)
            {
                if (_pool.Count >= Limit) continue;
                var material = new ShaderMaterial { Shader = _shader };
                var mesh = new MeshInstance3D { Mesh = _plane, MaterialOverride = material,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(mesh); pulse = new Pulse { Mesh = mesh, Material = material }; _pool.Add(pulse);
            }
            pulse.Cue = cue; pulse.Age = 0;
            pulse.Duration = profile == MatchPresentationProfile.Speed ? .62f : profile.IsDuel ? .82f : 1f;
            pulse.Mesh.GlobalTransform = pose;
            pulse.Mesh.GlobalPosition = new Vector3(pose.Origin.X, GlobalPosition.Y + .055f, pose.Origin.Z);
            pulse.Material.SetShaderParameter("progress", 0f);
            pulse.Material.SetShaderParameter("tint", new Color(profile.Accent));
            pulse.Material.SetShaderParameter("style", profile == MatchPresentationProfile.Speed ? 2f : profile.IsDuel ? 1f : 0f);
            TotalStarted++;
        }
        _obstacles = actors; UpdateVisibility(); SetProcess(ActiveCount > 0);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) { Clear(); return; }
        foreach (var pulse in _pool)
        {
            if (pulse.Cue is null) continue;
            pulse.Age += (float)delta;
            if (pulse.Age >= pulse.Duration) { Stop(pulse); continue; }
            pulse.Material.SetShaderParameter("progress", pulse.Age / pulse.Duration);
        }
        UpdateVisibility(); SetProcess(ActiveCount > 0);
    }

    private void UpdateVisibility()
    {
        if (ActiveCount == 0) { _obstacles = null; return; }
        var camera = GetViewport().GetCamera3D();
        foreach (var pulse in _pool)
            if (pulse.Cue is not null) pulse.Mesh.Visible = camera is not null && _obstacles is not null
                && _obstacles.Count <= 256 && HasClearProjection(pulse, camera);
    }

    private bool HasClearProjection(Pulse pulse, Camera3D camera)
    {
        var low = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var high = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (var index = 0; index < 4; index++)
        {
            var half = PlaneDiameter / 2;
            var point = new Vector3((index & 1) == 0 ? -half : half, 0, (index & 2) == 0 ? -half : half);
            var world = pulse.Mesh.ToGlobal(point);
            if (camera.IsPositionBehind(world)) return false;
            var screen = camera.UnprojectPosition(world);
            if (!float.IsFinite(screen.X) || !float.IsFinite(screen.Y)) return false;
            low = low.Min(screen); high = high.Max(screen);
        }
        var bounds = new Rect2(low, high - low).Grow(2);
        Span<Vector3> corners = stackalloc Vector3[4]; Span<Vector2> projected = stackalloc Vector2[4];
        foreach (var actor in _obstacles!.Values)
        {
            // Anonymous bodies reserve the same space; printed identities are never consulted.
            if (!Live(actor)) continue;
            actor.CopyHitCorners(corners);
            for (var index = 0; index < 4; index++)
            {
                var world = actor.ToGlobal(corners[index]);
                if (camera.IsPositionBehind(world)) return false;
                projected[index] = camera.UnprojectPosition(world);
            }
            if (ZoneBadgeGeometry.Intersects(projected, bounds)) return false;
        }
        return true;
    }

    private static void Stop(Pulse pulse) { pulse.Cue = null; pulse.Mesh.Visible = false; }
    public void Clear() { foreach (var pulse in _pool) Stop(pulse); _obstacles = null; SetProcess(false); }
    public override void _ExitTree()
    {
        Clear(); foreach (var pulse in _pool) pulse.Material.Dispose(); _plane?.Dispose();
        if (_lease) { _lease = false; if (--_users == 0) { _shader?.Dispose(); _shader = null; } }
    }
}
