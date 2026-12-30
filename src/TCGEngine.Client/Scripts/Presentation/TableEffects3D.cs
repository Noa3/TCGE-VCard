// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>World-local, one-shot accents. No controls, collision or copied face data.</summary>
internal partial class TableEffects3D : Node3D
{
    private const float Lifetime = .32f, Trail = .075f, Pulse = .20f;
    private const float PeakEnergy = .55f;
    private readonly List<Slot> _pool = new(6);
    private int _capacity, _amount, _lights, _active;
    internal bool Full => _active >= _capacity;

    private sealed class Slot
    {
        public readonly ParticleProcessMaterial Motion = new()
        {
            InitialVelocityMin = 2.5f, InitialVelocityMax = 4.3f,
            Gravity = new Vector3(0, -5, 0), LifetimeRandomness = .32f
        };
        public readonly GpuParticles3D Sparks;
        public readonly Trail3D Streak = new()
        {
            Visible = false, Emitting = false, Lifetime = .12f, Width = .036f,
            MaterialMode = LineBase3D.MaterialModeEnum.Add
        };
        public readonly OmniLight3D Light = new()
        {
            Visible = false, LightEnergy = 0, LightSpecular = 0, LightIndirectEnergy = 0,
            LightVolumetricFogEnergy = 0, ShadowEnabled = false, OmniRange = 2.1f,
            Position = Vector3.Up * .55f
        };
        public float Age;
        public bool Active;
        public CardActor3D? Source, Target;
        public bool Disclosed => VisibleCard(Source) && VisibleCard(Target);

        // A missing endpoint is a table/player anchor. A freed wrapper is not.
        private static bool VisibleCard(CardActor3D? actor) => actor is null ||
            IsInstanceValid(actor) && !actor.IsQueuedForDeletion() && actor.IsInsideTree()
            && actor.IsVisibleInTree() && actor.IsRevealed && actor.PresentedCard is not null;

        public Slot(Mesh mesh)
        {
            Sparks = new GpuParticles3D
            {
                Emitting = false, Visible = false, OneShot = true, LocalCoords = true,
                Lifetime = Lifetime, Explosiveness = .96f, FixedFps = 60,
                TrailLifetime = Trail,
                VisibilityAabb = new Aabb(-Vector3.One * 2, Vector3.One * 4),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                DrawPass1 = mesh, ProcessMaterial = Motion
            };
            if (mesh is TubeTrailMesh) Sparks.TrailEnabled = true;
            Sparks.AddChild(Light);
        }

        public void Stop()
        {
            Active = false; Source = Target = null;
            // Stopping emission alone leaves already spawned particles on screen.
            Sparks.Hide(); Sparks.Emitting = false;
            Streak.Hide(); Streak.Emitting = false; Streak.Clear();
            Light.Hide(); Light.LightEnergy = 0;
        }
    }

    public override void _Ready() => SetProcess(false);

    internal void SetPreferences(int quality, int preset, bool reducedMotion)
    {
        var capacity = reducedMotion || quality == 0 ? 0 : quality == 1 ? 2 : preset == 3 ? 6 : 4;
        if (capacity == _capacity) return;
        Clear();
        _capacity = capacity;
        _amount = capacity switch { 6 => 16, 4 => 12, _ => 7 };
        _lights = quality == 1 ? 1 : 2;
        // Prepare the first shared mesh and particle pipeline before a public event arrives.
        if (_capacity > 0 && _pool.Count == 0) Allocate();
    }

    private static Mesh SparkMesh()
    {
        var trails = RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";
        var material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled
        };
        if (!trails) return new BoxMesh { Size = Vector3.One * .046f, Material = material };
        material.UseParticleTrails = true;
        return new TubeTrailMesh { Radius = .016f, RadialSteps = 4, Sections = 4, SectionRings = 1, Material = material };
    }

    private Slot Allocate()
    {
        var slot = new Slot(_pool.Count > 0 ? _pool[0].Sparks.DrawPass1 : SparkMesh());
        slot.Sparks.Amount = _amount;
        _pool.Add(slot); AddChild(slot.Sparks); AddChild(slot.Streak);
        return slot;
    }

    internal void Burst(Vector3 origin, Vector3 direction, Color accent, float spread,
        CardActor3D? source = null, CardActor3D? target = null)
    {
        if (Full) return;
        var slot = _pool.Find(s => !s.Active) ?? Allocate();
        slot.Source = source; slot.Target = target;
        slot.Active = true; slot.Age = 0; _active++;
        slot.Motion.Direction = direction.Normalized(); slot.Motion.Spread = spread;
        slot.Motion.Color = accent.Lerp(Colors.White, .28f);
        slot.Sparks.Position = origin;
        if (slot.Sparks.Amount != _amount) slot.Sparks.Amount = _amount;
        slot.Sparks.Show(); slot.Sparks.Restart();
        if (_capacity >= 4 && source is not null)
        {
            slot.Streak.GlobalPosition = source.VisibleFaceCenter;
            slot.Streak.Color = accent with { A = .62f };
            slot.Streak.Show(); slot.Streak.Emitting = true;
        }
        if (!ClientPreferences.SteadyLights && _pool.Count(s => s.Light.Visible) < _lights)
        {
            slot.Light.LightColor = accent;
            slot.Light.LightEnergy = PeakEnergy;
            slot.Light.Show();
        }
        SetProcess(true);
    }

    // Recheck at once on disclosure changes as well as between snapshots.
    internal void Prune() => Advance(0);
    public override void _Process(double delta) => Advance((float)delta);

    private void Advance(float delta)
    {
        foreach (var slot in _pool)
        {
            if (!slot.Active) continue;
            slot.Age += delta;
            if (!slot.Disclosed || slot.Age >= Lifetime + Trail + .03f)
            {
                slot.Stop(); _active--;
                continue;
            }
            if (slot.Streak.Emitting && slot.Source is { } card)
            {
                slot.Streak.GlobalPosition = card.VisibleFaceCenter;
                if (slot.Age >= .28f) slot.Streak.Emitting = false;
            }
            if (!slot.Light.Visible) continue;
            var fade = Mathf.Max(0, 1 - slot.Age / Pulse);
            slot.Light.LightEnergy = PeakEnergy * fade * fade;
            if (fade == 0) slot.Light.Hide();
        }
        if (_active == 0) SetProcess(false);
    }

    internal void Clear()
    {
        foreach (var slot in _pool) slot.Stop();
        _active = 0; SetProcess(false);
    }
}