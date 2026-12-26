// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Convex projected card face against an upright screen badge, without native clipping allocations.</summary>
internal static class ZoneBadgeGeometry
{
    public static bool Intersects(ReadOnlySpan<Vector2> face, Rect2 badge)
    {
        if (face.Length < 3 || badge.Size.X <= 0 || badge.Size.Y <= 0) return false;
        var min = face[0]; var max = face[0]; double area = 0;
        for (var i = 0; i < face.Length; i++)
        {
            var p = face[i]; var next = face[(i + 1) % face.Length];
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y)) return true;
            min = new Vector2(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y));
            max = new Vector2(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y));
            area += (double)p.X * next.Y - (double)next.X * p.Y;
        }
        if (Math.Abs(area) < .00001 || max.X <= badge.Position.X || min.X >= badge.End.X
            || max.Y <= badge.Position.Y || min.Y >= badge.End.Y) return false;
        var center = badge.GetCenter(); var half = badge.Size * .5f;
        for (var i = 0; i < face.Length; i++)
        {
            var edge = face[(i + 1) % face.Length] - face[i];
            var axis = new Vector2(-edge.Y, edge.X);
            if (axis.LengthSquared() == 0) continue;
            var low = axis.Dot(face[0]); var high = low;
            foreach (var p in face) { var projection = axis.Dot(p); low = Math.Min(low, projection); high = Math.Max(high, projection); }
            var middle = axis.Dot(center);
            var radius = Math.Abs(axis.X) * half.X + Math.Abs(axis.Y) * half.Y;
            if (high <= middle - radius || low >= middle + radius) return false;
        }
        return true;
    }
}
