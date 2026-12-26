// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Broad-phase rectangle with an exact projected pile-face GUI hit test.</summary>
public partial class ProjectedPileHitArea : Control
{
    private readonly Vector2[] _face = new Vector2[4];
    public bool HasValidFace { get; private set; }

    public void SetFace(ReadOnlySpan<Vector2> projected, Rect2 bounds)
    {
        HasValidFace = false;
        if (projected.Length != _face.Length || !bounds.Position.IsFinite() || !bounds.Size.IsFinite()
            || bounds.Size.X <= 0 || bounds.Size.Y <= 0) return;
        double area = 0;
        for (var i = 0; i < _face.Length; i++)
        {
            if (!projected[i].IsFinite()) return;
            var next = projected[(i + 1) % _face.Length];
            area += (double)projected[i].X * next.Y - (double)next.X * projected[i].Y;
            _face[i] = projected[i] - bounds.Position;
        }
        if (Math.Abs(area) < .00001) return;
        Position = bounds.Position; Size = bounds.Size; HasValidFace = true;
    }

    public override bool _HasPoint(Vector2 point) => HasValidFace && point.IsFinite()
        && new Rect2(Vector2.Zero, Size).HasPoint(point) && Geometry2D.IsPointInPolygon(point, _face);
}
