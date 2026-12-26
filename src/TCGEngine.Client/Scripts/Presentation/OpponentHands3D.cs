// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Anonymous count markers, never card actors or references to hidden identities.</summary>
public partial class OpponentHands3D : Node3D
{
    // Extremely large hands retain their exact HUD count without unbounded nodes or unreadable fans.
    public const int MaxVisibleBacks = 24;
    private readonly Dictionary<PlayerId, Node3D> _fans = new();
    private PlaneMesh _mesh = null!;
    private StandardMaterial3D _material = null!;

    public override void _Ready()
    {
        _mesh = (PlaneMesh)GetNode<MeshInstance3D>("Template").Mesh.Duplicate();
        _material = (StandardMaterial3D)_mesh.SurfaceGetMaterial(0).Duplicate();
        var canvas = GetNode<SubViewport>("Canvas");
        GetNode<CardFace>("Canvas/Surface").SetCard(null, false);
        _material.AlbedoTexture = canvas.GetTexture();
        canvas.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    public void SetPresentation(MatchPresentationProfile profile)
    {
        if (GetNode<CardFace>("Canvas/Surface").SetBackPresentation(profile))
            GetNode<SubViewport>("Canvas").RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        SetVCardBacks(profile.IsStage);
        _stage = profile.IsStage;
    }

    private bool _stage;

    public void Apply(PlayerView view)
    {
        var opponents = view.Players.Where(p => p.Id != view.Viewer && !p.HasLost).DistinctBy(p => p.Id).ToArray();
        var shared = TableLayout.IsShared(view);
        var seats = shared ? TableLayout.Seats(view) : Array.Empty<TableSeat>();
        foreach (var id in _fans.Keys.Where(id => !opponents.Any(p => p.Id == id)).ToArray())
        {
            RemoveChild(_fans[id]); _fans[id].QueueFree(); _fans.Remove(id);
        }
        foreach (var player in opponents)
        {
            if (!_fans.TryGetValue(player.Id, out var fan))
            {
                fan = new Node3D { Name = "Player" + player.Id.Value };
                AddChild(fan); _fans.Add(player.Id, fan);
            }
            if (shared)
            {
                var seat = seats.Single(s => s.Player == player.Id);
                fan.Position = new Vector3(seat.X, 0, seat.Z).Normalized() * (TableGeometry.Apothem(seats.Count) - 1.05f);
                fan.Rotation = new Vector3(0, seat.Yaw, 0);
            }
            else
            {
                fan.Position = _stage ? new Vector3(0, 0, -6.25f) : new Vector3(.7f, 0, -6.4f);
                fan.Rotation = new Vector3(0, Mathf.Pi, 0);
            }
            // Only the public scalar count is used. Zone refs and AllKnownCards cannot affect a back.
            var count = Math.Clamp(player.HandSize, 0, MaxVisibleBacks);
            while (fan.GetChildCount() > count)
            {
                var retired = fan.GetChild(fan.GetChildCount() - 1);
                fan.RemoveChild(retired); retired.QueueFree();
            }
            while (fan.GetChildCount() < count)
                fan.AddChild(new MeshInstance3D { Mesh = _mesh, MaterialOverride = _material });
            var spacing = Math.Min(.43f, 4.5f / Math.Max(1, count - 1));
            for (var i = 0; i < count; i++)
            {
                var centered = i - (count - 1) * .5f;
                var t = count <= 1 ? 0 : centered * 2 / (count - 1);
                var back = fan.GetChild<MeshInstance3D>(i);
                back.MaterialOverride = BackMaterial(player.Id);
                back.Position = new Vector3(centered * spacing, .16f + i * .004f, -.12f * (1 - t * t));
                back.Rotation = new Vector3(0, t * .13f, 0);
            }
        }
    }

    /// <summary>The middle of an opponent's fan on the table, or null for a seat that shows none.</summary>
    public Vector3? Anchor(PlayerId player) => _fans.TryGetValue(player, out var fan) ? fan.ToGlobal(Vector3.Up * .2f) : null;

    public override void _ExitTree() { DisposeCardBacks(); _material?.Dispose(); _mesh?.Dispose(); }
}
