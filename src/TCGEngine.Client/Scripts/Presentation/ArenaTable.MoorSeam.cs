// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    // XY: disclosed forest/swamp expression. Z: signed vitality relative to this match's start.
    // W: one local loss ring's normalized age (-1 when inactive); never a damage event.
    private sealed class MoorBank
    {
        internal Vector4 Surface = new(0, 0, 0, -1);
        private PlayerId? _seat;
        private int? _publicScore;

        internal void Clear() { _seat = null; _publicScore = null; Surface = new(0, 0, 0, -1); }

        internal void Read(PlayerViewEntry player, EnvironmentWeights weights, int start, bool life, bool motion)
        {
            var other = Math.Max(weights.White, Math.Max(weights.Blue, weights.Red));
            var forest = Mathf.Clamp((weights.Green - other) * 1.8f, 0, 1);
            var swamp = Mathf.Clamp((weights.Black - other) * 1.8f, 0, 1);
            // A shared landscape never communicates a private total, even to its owner.
            int? score = life && player.ScoreIsPublic && !player.HasLost && start > 0 ? player.Score : null;
            var relative = score.HasValue ? ((double)score.Value - start) / start : 0d;
            var vitality = (float)Math.Clamp(relative / (relative >= 0 ? .30 : .65), -1d, 1d);
            var age = Surface.W;
            if (!motion || !score.HasValue || _seat != player.Id || !_publicScore.HasValue || forest + swamp == 0) age = -1;
            else if (score < _publicScore && Surface.X + Surface.Y > 0) age = 0;
            _seat = player.Id; _publicScore = score;
            Surface = new(forest, swamp, vitality, age);
        }

        internal bool Advance(float seconds, bool allowMotion)
        {
            if (Surface.W < 0) return false;
            var next = Surface.W + seconds / .85f;
            Surface.W = !allowMotion || next >= 1 ? -1 : next;
            return true;
        }
    }

    private readonly MoorBank _moorNear = new(), _moorFar = new();
    private sealed class BankRelief(Node3D root, string side)
    {
        private readonly MeshInstance3D _forest = Part(root, side + "Forest"), _swamp = Part(root, side + "Swamp"),
            _bloom = Part(root, side + "Bloom"), _fungi = Part(root, side + "Fungi"), _silt = Part(root, side + "Silt");

        internal int Display(Vector4 bank)
        {
            // Tied colours keep their water mix; never overlap two trunks in the same socket.
            var forest = bank.X > bank.Y && bank.X >= .20f;
            var swamp = bank.Y > bank.X && bank.Y >= .20f;
            _forest.Visible = forest; _swamp.Visible = swamp;
            _bloom.Visible = forest && bank.Z > 0; _fungi.Visible = swamp && bank.Z > 0;
            _silt.Visible = (forest || swamp) && bank.Z <= -.60f;
            return forest ? 1 : swamp ? -1 : 0;
        }
    }
    private Node3D _moorRelief = null!;
    private BankRelief _nearRelief = null!, _farRelief = null!;
    private MeshInstance3D _contact = null!;
    private readonly Dictionary<ulong, StandardMaterial3D> _moorFinishes = new();
    private readonly List<(MeshInstance3D Mesh, int Index)> _moorFinishSlots = new();
    private static MeshInstance3D Part(Node3D root, string name) => root.FindChild(name,true,false) as MeshInstance3D
        ?? throw new InvalidOperationException($"Missing MoorSeam relief: {name}");
    private void InitializeMoorRelief()
    {
        _moorRelief = GetNode<Node3D>("MoorSeam");
        _nearRelief = new(_moorRelief, "Near"); _farRelief = new(_moorRelief, "Far");
        _contact = Part(_moorRelief, "Contact");
        // The imported GLB preserves COLOR_0 but may not enable its material flag. Keep the
        // original culling/roughness for each surface, including the double-sided fern blades.
        foreach (var mesh in _moorRelief.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
        {
            var source = (StandardMaterial3D)mesh.Mesh.SurfaceGetMaterial(i);
            if (source.VertexColorUseAsAlbedo) continue;
            if (!_moorFinishes.TryGetValue(source.GetInstanceId(), out var finish))
            {
                finish = (StandardMaterial3D)source.Duplicate();
                finish.VertexColorUseAsAlbedo = true;
                _moorFinishes.Add(source.GetInstanceId(), finish);
            }
            mesh.SetSurfaceOverrideMaterial(i, finish);
            _moorFinishSlots.Add((mesh, i));
        }
        RefreshMoorRelief();
    }
    private void ReleaseMoorFinishes()
    {
        foreach (var (mesh, index) in _moorFinishSlots)
            if (IsInstanceValid(mesh)) mesh.SetSurfaceOverrideMaterial(index, null);
        foreach (var finish in _moorFinishes.Values) finish.Dispose();
        _moorFinishSlots.Clear(); _moorFinishes.Clear();
    }
    private void RefreshMoorRelief()
    {
        if (TailoredDuel || Quality == 0 || !_moorViewer.HasValue) { _moorRelief.Visible = false; return; }
        var near = _nearRelief.Display(_moorNear.Surface); var far = _farRelief.Display(_moorFar.Surface);
        _contact.Visible = near * far < 0;
        _moorRelief.Visible = near != 0 || far != 0;
    }
    private PlayerId? _moorViewer;
    private int _moorTurn, _moorStart;
    private string? _moorScoreId;
    private bool MoorMotion => Quality > 0 && !ReducedMotion;

    internal void ResetMoorBanks()
    {
        _moorNear.Clear(); _moorFar.Clear(); _moorViewer = null;
        _nearLand = _farLand = Vector4.Zero;
        PublishMoorSurface();
    }

    private void ApplyMoorBanks(PlayerView view, IReadOnlyDictionary<PlayerId, EnvironmentWeights> palette)
    {
        if (!_confluencePresentation || _sharedPresentation || view.Players.Count != 2 || view.Outcome is not null
            || view.Players[0].Id == view.Players[1].Id || !view.Players.Any(p => p.Id == view.Viewer))
        { if (_moorViewer.HasValue) ResetMoorBanks(); return; }
        var start = view.Score.StartingValue;
        if (_moorViewer != view.Viewer || view.TurnNumber < _moorTurn || _moorStart != start || _moorScoreId != view.Score.Id)
        { _moorNear.Clear(); _moorFar.Clear(); }
        _moorViewer = view.Viewer; _moorStart = start; _moorTurn = view.TurnNumber; _moorScoreId = view.Score.Id;
        var index = view.Players[0].Id == view.Viewer ? 0 : 1;
        var near = view.Players[index]; var far = view.Players[1-index];
        if (near.Id != _lastMoorNear || far.Id != _lastMoorFar) { _moorNear.Clear(); _moorFar.Clear(); }
        _lastMoorNear = near.Id; _lastMoorFar = far.Id;
        var life = LifeScores.IsLife(view.Score.Id);
        _moorNear.Read(near, palette[near.Id], start, life, MoorMotion);
        _moorFar.Read(far, palette[far.Id], start, life, MoorMotion);
        _nearLand = ReadLand(palette[near.Id]); _farLand = ReadLand(palette[far.Id]);
        PublishMoorSurface();
    }
    private PlayerId? _lastMoorNear, _lastMoorFar;

    private void PublishMoorSurface()
    {
        if (!_stone) return;
        PublishLandforms();
        RefreshMoorRelief();
        _water.SetShaderParameter("moor_near", _moorNear.Surface);
        _water.SetShaderParameter("moor_far", _moorFar.Surface);
    }

    private void AdvanceMoorRing(double delta)
    {
        if (_moorNear.Advance((float)delta, MoorMotion)) _water.SetShaderParameter("moor_near", _moorNear.Surface);
        if (_moorFar.Advance((float)delta, MoorMotion)) _water.SetShaderParameter("moor_far", _moorFar.Surface);
    }
}
