// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class CardArrivalVfx3D
{
    // Optional vertical decoration is conservative: crowded boards retain the ground ring.
    private const int ProjectionLimit = 256;
    private sealed class Obstacle
    {
        public CardActor3D? Actor;
        public readonly Vector2[] Quad = new Vector2[4];
    }
    private readonly List<Obstacle> _obstacles = new();
    private IReadOnlyDictionary<CardInstanceId, CardActor3D>? _actors;
    private int _obstacleCount;

    private void UpdateColumnVisibility()
    {
        if (ActiveCount == 0)
        {
            _actors = null;
            ReleaseUnusedObstacles(0);
            return;
        }
        var camera = GetViewport().GetCamera3D();
        var usable = _quality > 0 && camera is not null && IsInstanceValid(camera) && _actors is not null
            && _actors.Count <= ProjectionLimit;
        _obstacleCount = 0;
        Span<Vector3> corners = stackalloc Vector3[4];
        if (usable)
            foreach (var actor in _actors!.Values)
            {
                if (!HasLiveGeometry(actor)) continue;
                // Anonymous and face-down actors protect exactly the same geometry, with no identity lookup.
                if (camera!.IsPositionBehind(actor.GlobalPosition)) { usable = false; break; }
                if (_obstacles.Count == _obstacleCount) _obstacles.Add(new Obstacle());
                var obstacle = _obstacles[_obstacleCount++]; obstacle.Actor = actor;
                actor.CopyHitCorners(corners); var transform = actor.GlobalTransform;
                for (var index = 0; index < 4; index++) obstacle.Quad[index] = camera.UnprojectPosition(transform * corners[index]);
            }
        ReleaseUnusedObstacles(usable ? _obstacleCount : 0);
        foreach (var pulse in _pool)
            if (pulse.Actor is not null) pulse.Motes.Visible = usable && ColumnHasClearProjection(pulse, camera!);
    }

    private void ReleaseUnusedObstacles(int used)
    {
        // Keep the geometry buffers, not the cards that previously occupied their slots.
        for (var index = used; index < _obstacles.Count; index++) _obstacles[index].Actor = null;
        _obstacleCount = used;
    }

    private bool ColumnHasClearProjection(Pulse pulse, Camera3D camera)
    {
        var box = pulse.Motes.Mesh.GetAabb(); var transform = pulse.Motes.GlobalTransform;
        var low = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var high = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (var index = 0; index < 8; index++)
        {
            var point = transform * (box.Position + box.Size * new Vector3(index & 1, (index >> 1) & 1, (index >> 2) & 1));
            if (camera.IsPositionBehind(point)) return false;
            var projected = camera.UnprojectPosition(point);
            if (!float.IsFinite(projected.X) || !float.IsFinite(projected.Y)) return false;
            low = low.Min(projected); high = high.Max(projected);
        }
        var bounds = new Rect2(low, high - low).Grow(2);
        for (var index = 0; index < _obstacleCount; index++)
            if (_obstacles[index].Actor != pulse.Actor && ZoneBadgeGeometry.Intersects(_obstacles[index].Quad, bounds)) return false;
        return true;
    }
}
