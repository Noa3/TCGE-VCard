// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System;
using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Cosmetic tabletop-edge miniature. The parent owns the mount and its orientation.</summary>
public partial class ClashCaldera3D : Node3D
{
    private const string ArtPath = "res://Assets/Environment/ClashCaldera/Landform.tscn";
    private static readonly StringName Cycle = new("cycle");
    private ShaderMaterial? _melt;
    private Node3D? _cinders;
    private readonly Node3D[] _sparks = new Node3D[3];
    private double _seconds;
    private int? _seed;
    private bool _moving, _spattering;

    public override void _EnterTree()
    {
        VisibilityChanged += SyncProcessing;
        SyncProcessing();
    }

    public override void _Ready() => SyncProcessing();

    public override void _ExitTree()
    {
        VisibilityChanged -= SyncProcessing;
        SetProcess(false);
    }

    public void Configure(int seed, int quality, bool reducedMotion)
    {
        _moving = quality > 0 && !reducedMotion;
        _spattering = _moving && quality >= 2;
        Visible = quality > 0;
        if (Visible && _melt is null)
        {
            var art = GD.Load<PackedScene>(ArtPath).Instantiate<Node3D>();
            AddChild(art);
            _melt = (ShaderMaterial)art.GetNode<MeshInstance3D>("Flow").MaterialOverride;
            _cinders = art.GetNode<Node3D>("Cinders");
            for (int i = 0; i < _sparks.Length; i++) _sparks[i] = _cinders.GetChild<Node3D>(i);
        }
        if (Visible && _seed != seed)
        {
            _seed = seed;
            _seconds = (unchecked((uint)seed * 2654435761u) >> 16) * (12.0 / 65536.0);
            _melt!.SetShaderParameter(Cycle, (float)(_seconds / 12));
        }
        if (_cinders is not null) _cinders.Visible = _spattering;
        if (_spattering) PoseCinders();
        SyncProcessing();
    }

    private void SyncProcessing() => SetProcess(_moving && IsInsideTree() && IsVisibleInTree());

    public override void _Process(double delta)
    {
        if (!_moving || _melt is null || !IsVisibleInTree()) return;
        _seconds = (_seconds + delta) % 12.0;
        _melt.SetShaderParameter(Cycle, (float)(_seconds / 12));
        if (_spattering) PoseCinders();
    }

    private void PoseCinders()
    {
        // Three short ballistic arcs with long quiet intervals, all rooted in the lava lake.
        for (int i = 0; i < _sparks.Length; i++)
        {
            float t = (float)((_seconds + i * .23 + (i == 2 ? 1.67 : 0)) % 4) / (.88f + i * .12f);
            var spark = _sparks[i];
            spark.Visible = t < 1;
            if (!spark.Visible) continue;
            float arc = 4 * t * (1 - t);
            spark.Position = new Vector3(-.13f + .065f * i + (.20f - .19f * i) * t,
                .965f + (.50f + .12f * i) * arc, 1.42f + .09f * MathF.Sin(i * 3.9f) - .16f * t);
            spark.Scale = Vector3.One * (.22f + .78f * arc);
        }
    }
}
