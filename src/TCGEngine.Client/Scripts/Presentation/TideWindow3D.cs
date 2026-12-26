// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Local cosmetic in ArenaTable coordinates. Mount under LivingLandmarks, not a fitted patch.</summary>
public partial class TideWindow3D : Node3D
{
    private const string ScenePath = "res://Assets/Environment/TideWindow/TideWindow.tscn";
    private Node3D? _city;
    private readonly Node3D[] _divers = new Node3D[2], _tails = new Node3D[2];
    private ShaderMaterial? _water;
    private bool _moving;
    private int? _seed;
    private double _phase;
    private static readonly StringName TidePhase = "tide_phase";

    public override void _Ready() => SetProcess(_moving);

    public void Configure(TableSeat seat, int seatCount, int seed, bool city, bool swimmers, int quality, bool reducedMotion)
    {
        Visible = seatCount is >= 3 and <= 6 && quality > 0 && (city || swimmers);
        _moving = Visible && !reducedMotion;
        SetProcess(_moving);
        if (!Visible)
        {
            _seed = null;
            return;
        }

        // Behind the card rows and inside the stone lip, left of the seat centreline.
        // Use the table edge (not the differing triangle/other seat-centre distances).
        var p = TableGeometry.FromSeatLocal(System.Numerics.Vector2.Zero,
            new(-1.32f, TableGeometry.Apothem(seatCount) - 1.38f), seat.Yaw);
        Position = new(p.X, 0, p.Y);
        Rotation = new(0, seat.Yaw, 0);
        if (_city is null)
        {
            var art = GD.Load<PackedScene>(ScenePath).Instantiate<Node3D>();
            AddChild(art);
            _city = art.GetNode<Node3D>("City");
            _divers[0] = art.GetNode<Node3D>("Diver");
            _divers[1] = art.GetNode<Node3D>("Companion");
            for (int i = 0; i < _tails.Length; i++) _tails[i] = _divers[i].GetNode<Node3D>("Tail");
            _water = (ShaderMaterial)art.GetNode<MeshInstance3D>("Water").MaterialOverride;
        }
        _city.Visible = city;
        _divers[0].Visible = swimmers;
        _divers[1].Visible = swimmers && quality >= 2;
        if (_seed != seed)
        {
            _seed = seed;
            _phase = (unchecked((uint)seed) % 1024) * (Math.Tau / 1024);
        }
        Pose();
    }

    public override void _Process(double delta)
    {
        if (!_moving || !IsVisibleInTree()) return;
        _phase = (_phase + delta * .62) % Math.Tau;
        Pose();
    }

    private void Pose()
    {
        float phase = (float)_phase;
        _water!.SetShaderParameter(TidePhase, phase * 2);
        for (int i = 0; i < _divers.Length; i++)
        {
            if (!_divers[i].Visible) continue;
            float t = phase + i * MathF.PI, c = MathF.Cos(t), s = MathF.Sin(t);
            var stroke = MathF.Sin(6*t + i);
            // The long body axis is +X; face the tangent, not the centre of the orbit.
            _divers[i].Position = new(.65f*c, .175f + .004f*stroke, .21f*s);
            _divers[i].Rotation = new(.06f*stroke, MathF.Atan2(-.21f*c, -.65f*s), 0);
            _tails[i].Rotation = new(0, .19f*stroke, .055f*MathF.Cos(6*t + i));
        }
    }
}
