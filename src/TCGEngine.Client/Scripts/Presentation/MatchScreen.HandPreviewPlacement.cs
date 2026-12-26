// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private (Vector2 Size, Rect2 Area, float Clearance, int Seats, int Geometry, Vector2 Position)? _handPreviewPlacement;

    private void PositionSharedHandPreview(float clearance)
    {
        var area = PlaySurfaceRect();
        var size = _previewPanel.Size;
        // Reading/scrolling owns its location; reconsider pending geometry on pointer exit.
        if (_previewPanel.GetRect().HasPoint(Pointer)) return;
        var seatHash = new HashCode();
        foreach (var seat in _seatPanels.Values)
            if (seat.IsVisibleInTree()) seatHash.Add(seat.GetRect());
        var hash = seatHash.ToHashCode();
        var bodies = new HashCode();
        // Include effective offsets and projection, not only the camera node transform.
        bodies.Add(_camera.GetCameraTransform());
        bodies.Add(_camera.GetCameraProjection());
        foreach (var actor in _cards.Values)
        {
            bodies.Add(actor.GlobalTransform);
            bodies.Add(actor.CombatPose);
            bodies.Add(actor.Footprint);
        }
        var geometry = bodies.ToHashCode();
        var signature = (size, area, clearance, hash, geometry, _previewPanel.Position);
        if (_handPreviewPlacement == signature) return;
        var y = Math.Max(0, Math.Min(_previewHome.Y, clearance - size.Y));
        var right = Math.Max(_previewHome.X, area.End.X - size.X - 12);
        var top = Math.Min(y, area.Position.Y + 72);
        Span<Vector2> candidates = stackalloc Vector2[] {
            new(_previewHome.X, y), new(right, y), new(_previewHome.X, top), new(right, top) };
        Span<int> seatsCovered = stackalloc int[4]; seatsCovered.Clear();
        Span<int> cardsCovered = stackalloc int[4]; cardsCovered.Clear();
        foreach (var seat in _seatPanels.Values)
        {
            if (!seat.IsVisibleInTree()) continue;
            var bounds = seat.GetRect().Grow(4);
            for (var i = 0; i < candidates.Length; i++)
                if (bounds.Intersects(new Rect2(candidates[i], size))) seatsCovered[i]++;
        }
        Span<Vector3> corners = stackalloc Vector3[4];
        Span<Vector2> quad = stackalloc Vector2[4];
        // Only rendered geometry participates, including concealed bodies; no identity lookup.
        foreach (var actor in _cards.Values)
        {
            actor.CopyHitCorners(corners);
            for (var i = 0; i < corners.Length; i++)
                quad[i] = area.Position + _camera.UnprojectPosition(actor.ToGlobal(corners[i]));
            for (var i = 0; i < candidates.Length; i++)
                if (ZoneBadgeGeometry.Intersects(quad, new Rect2(candidates[i], size).Grow(4))) cardsCovered[i]++;
        }
        var best = -1;
        for (var i = 0; i < candidates.Length; i++)
        {
            var bounds = new Rect2(candidates[i], size);
            if (bounds.Position.X < 0 || bounds.Position.Y < 0 || bounds.End.X > area.End.X
                || bounds.End.Y > clearance || bounds.Grow(8).HasPoint(Pointer)) continue;
            // Keep public seat information first, then cover fewer card bodies. Stable order
            // retains the authored location on ties instead of introducing visual jitter.
            if (best < 0 || seatsCovered[i] < seatsCovered[best]
                || seatsCovered[i] == seatsCovered[best] && cardsCovered[i] < cardsCovered[best]) best = i;
        }
        if (best >= 0 && !_previewPanel.Position.IsEqualApprox(candidates[best]))
        {
            _previewPanel.Position = candidates[best];
            RefreshViewConnections();
        }
        _handPreviewPlacement = (size, area, clearance, hash, geometry, _previewPanel.Position);
    }
}
