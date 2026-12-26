// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class ArenaTable
{
    private Node3D? _frontRoot;
    private readonly TerrainFront3D?[] _fronts = new TerrainFront3D?[6];
    private readonly ClashCaldera3D?[] _calderas = new ClashCaldera3D?[6];
    private readonly ClashReef3D?[] _reefs = new ClashReef3D?[6];

    private void SetElementCoasts(bool show)
    {
        int count = _habitatSeats;
        int tier = show ? Quality : 0;
        if (_habitats is null || (tier == 0 && _frontRoot is null)) return;
        if (_frontRoot is null) { _frontRoot = new Node3D { Name = "Fronts" }; _habitats.AddChild(_frontRoot); }
        _frontRoot.Visible = tier > 0;
        bool duel = count == 2;
        Span<TerrainElement> kinds = stackalloc TerrainElement[6];
        for (int i = 0; i < count; i++) kinds[i] = ElementContact.Read(_parcels[i].Colour, _parcels[i].District);
        for (int i = 0; i < _fronts.Length; i++)
        {
            int q = i < count ? tier : 0;
            var kind = q > 0 ? kinds[i] : TerrainElement.None;
            if (kind == TerrainElement.Fire && _calderas[i] is null) {
                _calderas[i] = new ClashCaldera3D { Name = $"Caldera{i}" }; _habitats.AddChild(_calderas[i]);
            }
            if (kind == TerrainElement.Water && _reefs[i] is null) {
                _reefs[i] = new ClashReef3D { Name = $"Reef{i}" }; _habitats.AddChild(_reefs[i]);
            }
            if (kind is TerrainElement.Fire or TerrainElement.Water) {
                var coast = kind == TerrainElement.Fire ? (Node3D)_calderas[i]! : _reefs[i]!;
                // In the tight duel view the end bank curves around the corner. Mount the
                // headland on its shoulder, not beyond the top/bottom of the camera frustum.
                float end = i==0 ? 1f : -1f;
                float yaw = duel ? MathF.Atan2(.91f,.42f*end) : _scenery[i].Seat.Yaw;
                var outward = new Vector2(MathF.Sin(yaw),MathF.Cos(yaw));
                var tangent = new Vector2(outward.Y,-outward.X);
                float shoreWidth = duel ? 8.4f : TableGeometry.SectorHalfWidth(count,TableGeometry.Apothem(count));
                float breadth = Math.Clamp(shoreWidth*.41f,2.25f,4.4f);
                bool volcano = kind==TerrainElement.Fire;
                var rim = duel ? new Vector2(11.52f,end*4.95f)
                    : outward*(TableGeometry.Apothem(count)+.45f) - tangent*(shoreWidth*(volcano ? .53f : .22f));
                coast.Position = new(rim.X,volcano ? -.16f : .02f,rim.Y); coast.Rotation = new(0,yaw,0);
                // Increase the footprint, not water depth: the fish and seabed must stay above the underlying floor.
                coast.Scale = new(breadth,volcano ? Math.Min(2.15f,breadth*.70f) : .96f,duel ? 1.6f : breadth*.83f);
            }
            _calderas[i]?.Configure(_parcels[i].Seed, kind == TerrainElement.Fire ? q : 0, ReducedMotion);
            _reefs[i]?.Configure(_parcels[i].Seed, kind == TerrainElement.Water ? q : 0, ReducedMotion);

            if (q == 0) { _fronts[i]?.Configure(Vector2.Up,0,0,0,default,default,0,0,true); continue; }
            int j = (i+1) % count;
            // Outline vertex i+1 is the joint of sectors i and j. Its local +X is on i's bank.
            // The duel is one straight boundary, split at the compass into east and west arms.
            float a = duel ? (i==0 ? -MathF.PI/2 : MathF.PI/2) : _scenery[i].Seat.Yaw - MathF.PI/count;
            var axis = new Vector2(MathF.Sin(a),MathF.Cos(a));
            if (_fronts[i] is null && ElementContact.Between(kinds[i],kinds[j]) != ContactFinish.None) {
                _fronts[i] = new TerrainFront3D { Name = $"Edge{i}" }; _frontRoot.AddChild(_fronts[i]);
            }
            int seed = (_parcels[i].Seed ^ _parcels[j].Seed) + (duel ? i*61 : 0);
            _fronts[i]?.Configure(axis, duel ? 3.15f : 3.65f,
                duel ? 9.8f : TableGeometry.Radius(count) - .93f/MathF.Cos(MathF.PI/count),
                duel ? .043f : .052f, kinds[i], kinds[j], seed, q, ReducedMotion);
        }
    }
}
