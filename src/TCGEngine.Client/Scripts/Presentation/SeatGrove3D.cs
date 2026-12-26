// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Non-interactive woodland dressing. Parent owns the disclosed-source/format gate.
/// Mount directly under LivingLandmarks in ArenaTable coordinates, never under a scaled Patch.</summary>
public partial class SeatGrove3D : Node3D
{
    private const string Assets = "res://Assets/Environment/LivingGrove/";
    private Node3D? _copse, _bracken;
    private readonly Node3D[] _field = new Node3D[2];
    private ShaderMaterial? _paint;
    private static readonly StringName Breeze = new("breeze");
    private (TableSeat Seat, int Count, int Seed)? _layout;
    private bool _animated;
    private double _phase;

    public override void _EnterTree()
    {
        VisibilityChanged += SyncProcessing;
        if (_copse is not null && _paint is null) BindPaint();
        SyncProcessing();
    }

    public override void _Ready() => SyncProcessing();

    public void Configure(TableSeat seat, int seatCount, int seed, bool enabled, int quality, bool reducedMotion)
    {
        Visible = enabled && quality > 0 && seatCount is >= 3 and <= 6;
        _animated = Visible && !reducedMotion;
        if (Visible && _layout != (seat, seatCount, seed))
        {
            if (_copse is null)
            {
                _copse = Mount("shoulder-copse.glb", "ShoulderCopse");
                _bracken = Mount("bracken-drift.glb", "InnerBracken");
                _field[0] = Mount("shoulder-copse.glb", "FieldCopse");
                _field[1] = Mount("shoulder-copse.glb", "SecondCopse");
                BindPaint();
            }
            // The first playable row starts at this radial. Retreat just inside its
            // corner, where even tall leaves project clear at the 45-degree seat camera.
            var inner = new Vector2(seat.X, seat.Z).Length() - TableGeometry.BattlefieldDepth / 2;
            var angle = MathF.PI / seatCount;
            var retreat = seatCount switch { 3 => 1.0f, 4 => 1.4f, 5 => 1.55f, _ => 1.65f };
            var radial = inner - retreat;
            var seamInset = seatCount switch { 3 => .825f, 4 => .54f, _ => .62f };
            var x = -TableGeometry.SectorHalfWidth(seatCount, radial) + seamInset / MathF.Cos(angle);
            var flip = (seed & 1) == 0 ? 0 : MathF.PI;
            // PolygonTable.Surface base is Y=0, habitat relief is 0..0.056. The
            // model has buried feet and raised hummocks, not a floating floor card.
            Position = Vector3.Zero;
            Rotation = new Vector3(0, seat.Yaw, 0);
            Place(_copse!, x, radial, MathF.PI / 2 - angle + flip, seatCount == 3 ? .69f : .96f);
            var driftRadius = inner - .65f;
            var driftX = TableGeometry.SectorHalfWidth(seatCount, driftRadius) - .63f / MathF.Cos(angle);
            Place(_bracken!, driftX, driftRadius, angle - MathF.PI / 2 + flip, .86f);
            // Taller groups grow inside the court only when the occupied layout leaves a clearing.
            for (var i=0; i<_field.Length; i++) {
                var offset = i==0 ? .66f : -.14f;
                var side = i==0 ? -1f : 1f;
                var width = TableGeometry.FieldHalfWidth(seatCount, offset);
                var size = (seatCount==3 ? 1.78f : 1.24f) * (i==0 ? 1f : .83f);
                var margin = .92f*size/MathF.Cos(angle);
                Place(_field[i], side*Math.Max(0, width-margin), inner+TableGeometry.BattlefieldDepth*.5f+offset,
                    (.39f+1.87f*i)+flip, size);
            }
            _phase = ((uint)seed % 1009) * (Math.Tau / 1009);
            _paint?.SetShaderParameter(Breeze, (float)_phase);
            _layout = (seat, seatCount, seed);
        }
        SyncProcessing();
    }

    internal void FitClearings(List<ArenaTable.CourtPath> paths)
    {
        if (_copse is null) return;
        foreach (var group in _field) {
            var p = group.GlobalPosition; var point = new Vector2(p.X,p.Z);
            // Cover the full canopy footprint and its projection at the 45-degree camera.
            float clearance = 2.02f*group.Scale.X + .28f;
            bool clear = true;
            foreach (var card in paths) {
                var line = card.To-card.From; var length = line.LengthSquared();
                var t = length>0 ? Mathf.Clamp((point-card.From).Dot(line)/length,0f,1f) : 0f;
                var r = clearance+card.Radius;
                if (point.DistanceSquaredTo(card.From+t*line)<r*r) { clear=false; break; }
            }
            group.Visible = clear;
        }
    }

    private Node3D Mount(string file, string name)
    {
        var branch = GD.Load<PackedScene>(Assets + file).Instantiate<Node3D>();
        branch.Name = name;
        foreach (var mesh in branch.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            mesh.ExtraCullMargin = .02f;
        }
        AddChild(branch);
        return branch;
    }

    private static void Place(Node3D branch, float x, float z, float yaw, float size)
    {
        branch.Position = new Vector3(x, 0, z);
        branch.Rotation = new Vector3(0, yaw, 0);
        branch.Scale = Vector3.One * size;
    }

    private void BindPaint()
    {
        _paint = new ShaderMaterial { Shader = GD.Load<Shader>(Assets + "woodland-wind.gdshader") };
        _paint.SetShaderParameter(Breeze, (float)_phase);
        foreach (var mesh in FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            mesh.MaterialOverride = _paint;
    }

    private void SyncProcessing() => SetProcess(_animated && IsInsideTree() && IsVisibleInTree());

    public override void _Process(double delta)
    {
        if (!_animated || !IsVisibleInTree() || _paint is null) return;
        _phase = (_phase + delta * 1.12) % Math.Tau;
        _paint.SetShaderParameter(Breeze, (float)_phase);
    }

    public override void _ExitTree()
    {
        VisibilityChanged -= SyncProcessing;
        SetProcess(false);
        if (_paint is null) return;
        foreach (var mesh in FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            mesh.MaterialOverride = null;
        _paint.Dispose();
        _paint = null;
    }
}
