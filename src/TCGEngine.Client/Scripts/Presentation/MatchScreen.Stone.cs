// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private Node3D[]? _stoneSeats;
    private readonly Node3D[] _seatInscriptions = new Node3D[2];
    private readonly MeshInstance3D[] _seatDies = new MeshInstance3D[2];
    private readonly Color?[] _seatTints = new Color?[2];
    private Aabb _seatTable, _seatBase;
    private float _seatFloorY;
    private readonly Vector4[] _stoneSocketData = new Vector4[2];
    private float _stoneHudInset;

    private bool HasStoneSeats => _view is { Players.Count: 2 } view && _presentation.PriorityTable
        && (view.Players[0].Id == view.Viewer || view.Players[1].Id == view.Viewer);

    private void AlignStoneHud(float inputRight)
    {
        // Expand reveals the outside of the table. Keep the original seat columns in the
        // central play area rather than unprojecting the extra margin onto the far surround.
        var authoredWidth = GetWindow().ContentScaleSize.X;
        var inset = HasStoneSeats && authoredWidth > 0 ? Math.Max(0, (Size.X-authoredWidth)*.5f) : 0;
        var shift = inset - _stoneHudInset;
        if (shift != 0)
        {
            GetNode<Control>("Player").Position += Vector2.Right*shift;
            GetNode<Control>("Opponent").Position += Vector2.Right*shift;
            _hand.OffsetLeft += shift;
            _stoneHudInset = inset;
        }
        // Symmetric hand margins keep the fan centred and its input surface off the HUD.
        _hand.OffsetRight = inputRight - 4f - inset;
    }

    private void PositionStoneSeats()
    {
        var visible = HasStoneSeats;
        if (_stoneSeats is null && visible)
        {
            var scene = GD.Load<PackedScene>("res://Assets/Environment/Stone/stone-seat.glb");
            using var inscription = ResourceLoader.Load<PackedScene>("res://Scenes/Match/seat-inscription.tscn", cacheMode: ResourceLoader.CacheMode.Ignore);
            _stoneSeats = new[] { scene.Instantiate<Node3D>(), scene.Instantiate<Node3D>() };
            Aabb Bounds(string name)
            {
                var surface = _world.GetNode<MeshInstance3D>(name);
                return surface.Transform * surface.GetAabb();
            }
            _seatTable = Bounds("Surface"); _seatBase = Bounds("Base"); _seatFloorY = Bounds("StoneSurround").End.Y;
            for (var i = 0; i < _stoneSeats.Length; i++)
            {
                _stoneSeats[i].Name = "StoneSeat" + i; _world.AddChild(_stoneSeats[i]);
                // Sibling insert: preserve the imported hardware and its original 17-mesh hierarchy.
                var plate = _seatInscriptions[i] = inscription.Instantiate<Node3D>();
                plate.Name = "SeatInscription" + i;
                var unused = i == 0 ? "Far" : "Near";
                plate.GetNode<Node3D>(unused + "Die").Visible = false;
                plate.GetNode<Node3D>(unused + "Inlay").Visible = false;
                _seatDies[i] = plate.GetNode<MeshInstance3D>(i == 0 ? "NearDie" : "FarDie");
                _world.AddChild(plate);
            }
        }
        if (_stoneSeats is null) return;
        var arena = GetNode<Control>("Arena");
        for (var i = 0; i < _stoneSeats.Length; i++)
        {
            var mount = _stoneSeats[i]; var plate = _seatInscriptions[i];
            var parent = GetNode<Control>(i == 0 ? "Player" : "Opponent");
            var hud = parent.GetChildren().OfType<DuelPlayerHud>().FirstOrDefault();
            var crest = hud?.GetNodeOrNull<LifeCrest>("Crest");
            bool physical = visible && crest is not null && crest.IsVisibleInTree();
            crest?.SetPhysicalBacking(physical);
            mount.Visible = plate.Visible = physical;
            if (!physical || crest is null) { _stoneSocketData[i] = Vector4.Zero; continue; }
            if (_seatTints[i] != crest.PublicTint)
            {
                _seatTints[i] = crest.PublicTint;
                _seatDies[i].SetInstanceShaderParameter("public_tint", crest.PublicTint);
            }
            // The score stays crisp 2D UI; its supporting stone is lit world geometry.
            // Unproject the actual responsive HUD, never a fixed-resolution pixel guess.
            var center = crest.GlobalPosition + new Vector2(83,55) - arena.GlobalPosition;
            Vector3 Ground(Vector2 pixel, float height)
            {
                var origin = _world.ToLocal(_camera.ProjectRayOrigin(pixel));
                var direction = _world.GlobalTransform.Basis.Inverse() * _camera.ProjectRayNormal(pixel);
                return origin + direction * ((height - origin.Y) / direction.Y);
            }
            // Intersect each receiving plane at its own height, including the narrow plinth ledge.
            static bool Covers(Aabb b, Vector3 p) => p.X >= b.Position.X && p.X <= b.End.X && p.Z >= b.Position.Z && p.Z <= b.End.Z;
            var position = Ground(center, _seatTable.End.Y);
            if (!Covers(_seatTable, position)) position = Ground(center, _seatBase.End.Y);
            if (!Covers(_seatBase, position)) position = Ground(center, _seatFloorY);
            var scaleX = position.DistanceTo(Ground(center + new Vector2(72,0), position.Y)) / 1.13f;
            var scaleZ = position.DistanceTo(Ground(center + new Vector2(0,72), position.Y)) / 1.13f;
            mount.Position = position;
            mount.Scale = new Vector3(scaleX, Math.Min(scaleX,scaleZ), scaleZ);
            // Turn the circular die INSIDE the ring toward the projected score. Off-axis rays on
            // ultrawide are not parallel to world Z. Use the actual engraved counter-floor height.
            var scoreCenter = crest.GetNode<Label>("Score").GetGlobalRect().GetCenter() - arena.GlobalPosition;
            var dial = mount.Transform.AffineInverse() * Ground(scoreCenter, position.Y + .055f * mount.Scale.Y);
            plate.Transform = mount.Transform * new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(dial.X, dial.Z)), Vector3.Zero);
            _stoneSocketData[i] = new Vector4(position.X,position.Z,.79f*scaleX,.79f*scaleZ);
        }
        _world.SetStoneSockets(_stoneSocketData,new Vector2(_stoneSeats[0].Position.Y,_stoneSeats[1].Position.Y),_camera.GlobalPosition);
    }
}
