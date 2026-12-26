// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System;
using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Offshore decoration in rim-local metres. The parent owns mounting and disclosure.</summary>
public partial class ClashReef3D : Node3D
{
    private const string Art = "res://Assets/Environment/ClashReef/";
    private static readonly StringName TidePhase = new("tide_phase");
    private const int MediumCount = 4, HighCount = 6;
    private readonly Node3D[] _fish = new Node3D[HighCount], _tails = new Node3D[HighCount];
    private ShaderMaterial? _veil;
    private int? _seed;
    private int _count;
    private double _phase;
    private bool _moving;

    public override void _Ready() => SetProcess(_moving);

    public void Configure(int seed, int quality, bool reducedMotion)
    {
        Visible = quality > 0;
        _moving = Visible && !reducedMotion;
        SetProcess(_moving);
        if (!Visible) return;
        if (_veil is null) Build();
        if (_seed != seed)
        {
            _seed = seed;
            _phase = (unchecked((uint)seed * 2654435761u) >> 8) * (Math.Tau / 16777216.0);
        }
        _count = quality >= 2 ? HighCount : MediumCount;
        for (var i = 0; i < HighCount; ++i) _fish[i].Visible = i < _count;
        Pose();
    }

    private void Build()
    {
        // These meshes carry linear glTF COLOR_0 pigment, including the fish markings.
        // Do not depend on an importer-generated material opting into vertex albedo.
        var pigment = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .84f };
        Node3D Painted(PackedScene scene, StandardMaterial3D? finish = null)
        {
            var instance = scene.Instantiate<Node3D>();
            if (instance is MeshInstance3D mesh) mesh.MaterialOverride = finish ?? pigment;
            foreach (var child in instance.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                child.MaterialOverride = finish ?? pigment;
            return instance;
        }
        var submerged = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .93f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, RenderPriority = -2 };
        var bed = Painted(GD.Load<PackedScene>(Art + "Shelf.glb"), submerged);
        bed.Name = "Bed";
        AddChild(bed);
        var coral = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .88f,
            AlbedoColor = new Color(.60f,.79f,.76f) };
        bed.AddChild(Painted(GD.Load<PackedScene>(Art + "Colonies.glb"), coral));
        var water = GD.Load<PackedScene>(Art + "Water.tscn").Instantiate<MeshInstance3D>();
        AddChild(water);
        _veil = (ShaderMaterial)water.MaterialOverride;
        var school = new Node3D { Name = "School" };
        AddChild(school);
        var bodyScene = GD.Load<PackedScene>(Art + "Bannerfish.glb");
        var tailScene = GD.Load<PackedScene>(Art + "ForkTail.glb");
        for (int i = 0; i < HighCount; ++i)
        {
            var fish = new Node3D { Name = $"Bannerfish{i + 1}", Scale = Vector3.One * (1.12f - .07f * (i % 3)) };
            school.AddChild(fish);
            fish.AddChild(Painted(bodyScene));
            var tail = Painted(tailScene);
            tail.Name = "Tail";
            tail.Position = new(-.14f, 0, 0);
            fish.AddChild(tail);
            _fish[i] = fish;
            _tails[i] = tail;
        }
    }

    public override void _Process(double delta)
    {
        if (!_moving || !IsVisibleInTree()) return;
        _phase = (_phase + .36 * delta) % Math.Tau;
        Pose();
    }

    private void Pose()
    {
        float phase = (float)_phase;
        _veil!.SetShaderParameter(TidePhase, phase);
        for (int i = 0; i < _count; ++i)
        {
            // Two staggered files leave space to swing each tail through the bend.
            float a = phase + (i / 2) * 1.12f + (i % 2) * .56f;
            float c = MathF.Cos(a), s = MathF.Sin(a);
            float rx = 1.18f + .22f * (i % 2), rz = .27f + .21f * (i % 2);
            float stroke = MathF.Sin(28f * phase + i * 1.9f);
            _fish[i].Position = new(rx*c, -.208f - .036f*(i % 3) + .012f*MathF.Sin(2*a), 1.875f + rz*s);
            _fish[i].Rotation = new(0, MathF.Atan2(-rz*c, -rx*s), 0);
            _tails[i].Rotation = new(0, .54f * stroke, 0);
        }
    }
}
