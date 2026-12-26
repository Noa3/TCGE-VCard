// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Bounded reusable effects. Revoked references are removed before the next render.</summary>
public partial class CardArrivalVfx3D : Node3D
{
    private const float GroundDiameter = 2.7f;
    private sealed class Pulse
    {
        public Node3D Root = null!;
        public MeshInstance3D Ground = null!, Motes = null!;
        public ShaderMaterial Ring = null!, Column = null!;
        public CardActor3D? Actor;
        public float Age, Duration;
    }
    private readonly List<Pulse> _pool = new();
    private PlaneMesh _plane = null!;
    private CylinderMesh _cylinder = null!;
    private Shader _shader = null!;
    private Texture2D _seal = null!;
    private static Texture2D? _sharedSeal;
    private static Shader? _sharedShader;
    private static int _assetUsers;
    private bool _assetLease;
    private int _quality = 1;
    private bool _reduced;
    public int ActiveCount => _pool.Count(p => p.Actor is not null);
    public int PoolSize => _pool.Count;
    public int TotalStarted { get; private set; }
    public IReadOnlyList<CardInstanceId> ActiveCards => _pool.Where(p => p.Actor is not null).Select(p => p.Actor!.CardId).ToArray();

    private static bool HasLiveGeometry(CardActor3D? actor) => actor is not null && IsInstanceValid(actor)
        && !actor.IsQueuedForDeletion() && actor.IsInsideTree() && actor.IsVisibleInTree();

    private static bool CanAnimate(CardActor3D? actor) => HasLiveGeometry(actor)
        && actor!.IsRevealed && actor.PresentedCard is not null;

    public override void _Ready()
    {
        _shader = _sharedShader ??= GD.Load<Shader>("res://Shaders/card-arrival.gdshader");
        _seal = _sharedSeal ??= GD.Load<Texture2D>("res://Assets/Vfx/arrival-seal.png");
        _assetUsers++; _assetLease = true;
        _plane = new PlaneMesh { Size = Vector2.One * GroundDiameter };
        _cylinder = new CylinderMesh { TopRadius = 1.17f, BottomRadius = 1.17f, Height = 1.05f, RadialSegments = 48, CapTop = false, CapBottom = false };
        SetProcess(false);
    }
    public void SetPreferences(int quality, bool reduced)
    {
        _quality = Math.Clamp(quality,0,2); _reduced = reduced;
        if (reduced) { Clear(); return; }
        foreach (var pulse in _pool) pulse.Motes.Visible = _quality > 0;
        foreach (var pulse in _pool.Where(p => p.Actor is not null).Skip(Limit).ToArray()) Stop(pulse);
        UpdateColumnVisibility();
    }
    private int Limit => _quality == 0 ? 4 : _quality == 1 ? 8 : 12;

    public void Apply(PublicPresentationDelta changes, IReadOnlyDictionary<CardInstanceId, CardActor3D> actors, MatchPresentationProfile profile)
    {
        if (changes.IsBaseline) Clear();
        if (_reduced) { Clear(); return; }
        _actors = actors;
        foreach (var pulse in _pool.Where(p => p.Actor is not null).ToArray())
            if (!CanAnimate(pulse.Actor) || !actors.TryGetValue(pulse.Actor!.CardId, out var current) || current != pulse.Actor) Stop(pulse);

        foreach (var cue in changes.Cards.Take(Limit))
        {
            if (!actors.TryGetValue(cue.Card, out var actor) || !CanAnimate(actor)) continue;
            var pulse = _pool.FirstOrDefault(p => p.Actor == actor);
            if (pulse is null && ActiveCount < Limit) pulse = _pool.FirstOrDefault(p => p.Actor is null);
            if (pulse is null && _pool.Count < Limit) { pulse = CreatePulse(); _pool.Add(pulse); }
            pulse ??= _pool.Where(p => p.Actor is not null).MaxBy(p => p.Age / p.Duration)!;
            pulse.Actor = actor; pulse.Age = 0; pulse.Duration = profile == MatchPresentationProfile.Speed ? .75f : profile.IsDuel ? 1.1f : 1.35f;
            var tint = Tint(actor.PresentedCard,profile);
            foreach (var material in new[] { pulse.Ring,pulse.Column })
            {
                material.SetShaderParameter("tint",tint); material.SetShaderParameter("progress",0f);
                material.SetShaderParameter("style", profile == MatchPresentationProfile.Speed ? 2f : profile.IsDuel ? 1f : 0f);
                material.SetShaderParameter("reveal",cue.Kind == BoardCueKind.Reveal ? 1f : 0f);
                material.SetShaderParameter("strength",cue.Kind == BoardCueKind.Reveal ? .55f : 1f);
            }
            pulse.Root.Visible = true; pulse.Motes.Visible = _quality > 0; Place(pulse); TotalStarted++;
        }
        UpdateColumnVisibility();
        SetProcess(ActiveCount > 0);
    }
    private Pulse CreatePulse()
    {
        var p = new Pulse { Root = new Node3D { Visible = false }, Ring = new ShaderMaterial { Shader = _shader }, Column = new ShaderMaterial { Shader = _shader } };
        // The object-to-Variant conversion owns a native texture reference independently
        // of _seal. Release that temporary after the material has copied the parameter;
        // otherwise the last scene owner still waits for a managed finalizer to free it.
        using var seal = (Variant)_seal;
        p.Ring.SetShaderParameter("seal",seal); p.Column.SetShaderParameter("column",true);
        p.Ground = new MeshInstance3D { Mesh = _plane, MaterialOverride = p.Ring, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        p.Root.AddChild(p.Ground);
        p.Motes = new MeshInstance3D { Mesh = _cylinder, MaterialOverride = p.Column, Position = new Vector3(0,.54f,0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        p.Root.AddChild(p.Motes); AddChild(p.Root); return p;
    }
    private static void Place(Pulse p)
    {
        p.Root.GlobalPosition = p.Actor!.GlobalPosition - new Vector3(0,.035f,0);
        p.Root.Scale = p.Actor.Scale;
        p.Root.Rotation = new Vector3(0,p.Actor.Rotation.Y,0);
        // Keep the full-card motif, but do not give a compact square the same oversized halo.
        // Scale this pulse's instance, never the shared mesh or the independently gated column.
        var diameter = Math.Min(GroundDiameter, Math.Max(p.Actor.Footprint.X, p.Actor.Footprint.Y) * 1.5f);
        p.Ground.Scale = Vector3.One * (diameter / GroundDiameter);
    }
    private static Color Tint(CardView card, MatchPresentationProfile profile)
    {
        if (!profile.PriorityTable) return new Color(profile.Accent);
        var colors = card.Farben.Select(c => c.ToLowerInvariant() switch {
            "white" or "w" => new Color("ffe1a1"), "blue" or "u" => new Color("69cfff"),
            "black" or "b" => new Color("cf92ef"), "red" or "r" => new Color("ff9a69"),
            "green" or "g" => new Color("8aefbb"), _ => new Color("d9c492") }).ToArray();
        return colors.Length == 0 ? new Color("d9c492") : new Color(colors.Average(c => c.R),colors.Average(c => c.G),colors.Average(c => c.B));
    }
    private static void Stop(Pulse pulse) { pulse.Actor = null; pulse.Root.Visible = false; }
    public void Clear() { foreach (var pulse in _pool) Stop(pulse); _actors = null; _obstacles.Clear(); SetProcess(false); }
    public override void _Process(double delta)
    {
        foreach (var pulse in _pool)
        {
            if (pulse.Actor is null) continue;
            pulse.Age += (float)delta;
            if (!CanAnimate(pulse.Actor) || pulse.Age >= pulse.Duration) { Stop(pulse); continue; }
            Place(pulse); var progress = pulse.Age / pulse.Duration;
            pulse.Ring.SetShaderParameter("progress",progress); pulse.Column.SetShaderParameter("progress",progress);
        }
        UpdateColumnVisibility();
        if (ActiveCount == 0) SetProcess(false);
    }
    public override void _ExitTree()
    {
        Clear();
        foreach (var pulse in _pool) { pulse.Ring.Dispose(); pulse.Column.Dispose(); }
        _plane?.Dispose(); _cylinder?.Dispose();
        // Shared ResourceLoader wrappers outlive overlapping scenes, but never the last
        // owner: a managed finalizer can otherwise run after the renderer has shut down.
        if (_assetLease)
        {
            _assetLease = false;
            if (--_assetUsers == 0)
            {
                _sharedSeal?.Dispose(); _sharedSeal = null;
                _sharedShader?.Dispose(); _sharedShader = null;
            }
        }
    }
}
