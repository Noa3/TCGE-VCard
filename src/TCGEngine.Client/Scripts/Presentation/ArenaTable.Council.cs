// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using System.Globalization;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private Node3D? _councilRoot;
    private readonly MeshInstance3D[] _councilNumbers = new MeshInstance3D[6];
    private Vector2 _councilRight;
    private MeshInstance3D? _councilRing;
    private Material? _councilBasalt;
    private (int Count, int First) _councilOrder;

    private void SetCouncilSeats(IReadOnlyList<TableSeat> seats)
    {
        var order = (seats.Count, seats.Count == 0 ? 0 : seats[0].Number);
        if (order == _councilOrder) return;
        _councilOrder = order;
        if (_councilRoot is null && seats.Count > 0)
        {
            _councilRoot = new Node3D { Name = "CouncilSeals" }; AddChild(_councilRoot);
            var scene = GD.Load<PackedScene>("res://Scenes/Match/council-seal.tscn");
            _councilRing = GetNode<MeshInstance3D>("SharedCentre/Centre_carved_basalt");
            _councilBasalt = GD.Load<Material>("res://Assets/Environment/Stone/council-basalt.tres");
            for (var n = 1; n <= 6; n++)
            {
                var seal = scene.Instantiate<Node3D>();
                var number = n.ToString(CultureInfo.InvariantCulture);
                seal.Name = "Seat" + number;
                var digit = _councilNumbers[n - 1] = seal.GetNode<MeshInstance3D>("Number");
                ((TextMesh)digit.Mesh).Text = number;
                _councilRoot.AddChild(seal);
            }
        }
        if (_councilRoot is null) return;
        for (int i = 0; i < _councilRoot.GetChildCount(); i++) _councilRoot.GetChild<Node3D>(i).Visible = i < seats.Count;
        foreach (var seat in seats)
        {
            var seal = _councilRoot.GetChild<Node3D>(seat.Number - 1);
            // A triangular table has no room on its centreline between the field and binding.
            // Move along the short side of that field instead of encroaching on the cards.
            var local = new System.Numerics.Vector2(seats.Count == 3 ? 2.65f : 0, -3.18f);
            var p = TableGeometry.FromSeatLocal(new(seat.X, seat.Z), local, seat.Yaw);
            seal.Position = new Vector3(p.X, 0, p.Y);
            var turn = new Basis(Vector3.Up, seat.Yaw);
            seal.GetNode<MeshInstance3D>("Joint").Transform = new Transform3D(turn, turn * new Vector3(0, .020f, .819f));
        }
        UpdateCouncilVisibility();
    }

    // Keep the type plane horizontal; only the index turns with the actual camera heading.
    public void AlignCouncilNumbers(Vector3 cameraRight)
    {
        if (_councilRoot is not { Visible: true }) return;
        var right = new Vector2(cameraRight.X, cameraRight.Z);
        if (_councilRight.IsEqualApprox(right)) return;
        _councilRight = right;
        var type = new Basis(Vector3.Up, Mathf.Atan2(-right.Y, right.X)) * new Basis(Vector3.Right, -Mathf.Pi / 2);
        foreach (var digit in _councilNumbers) digit.Basis = type;
    }

    private void UpdateCouncilVisibility()
    {
        if (_councilRoot is null) return;
        var visible = _sharedPresentation && _confluencePresentation && _councilOrder.Count > 0;
        _councilRoot.Visible = visible;
        if (_councilRing is not null) _councilRing.MaterialOverride = visible ? _councilBasalt : null;
    }
}
