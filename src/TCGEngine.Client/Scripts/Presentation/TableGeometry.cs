// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Numerics;

namespace TCGEngine.Client.Presentation;

/// <summary>One regular polygon drives the physical rim, seats, UVs and camera bounds.</summary>
public static class TableGeometry
{
    public const float BattlefieldWidth = 6.3f;
    public const float BattlefieldDepth = 4.5f;
    public const float SideDockOffset = 4.3f;
    public const float FocusHalfWidth = 5.3f;
    public static float Apothem(int sides)
    {
        if (sides is < 3 or > 6) throw new ArgumentOutOfRangeException(nameof(sides), "Shared tables support 3–6 seats.");
        return 7.5f + sides;
    }

    public static float Radius(int sides) => Apothem(sides) / MathF.Cos(MathF.PI / sides);

    // The near edge is horizontal, with its normal toward the viewer (+Z).
    public static Vector2[] Outline(int sides, float inset = 0)
    {
        var apothem = Apothem(sides);
        if (!float.IsFinite(inset) || inset < 0 || inset >= apothem) throw new ArgumentOutOfRangeException(nameof(inset));
        var radius = (apothem - inset) / MathF.Cos(MathF.PI / sides);
        return Enumerable.Range(0, sides).Select(i => {
            var angle = (i * 2 - 1) * MathF.PI / sides;
            return new Vector2(-MathF.Sin(angle) * radius, MathF.Cos(angle) * radius);
        }).ToArray();
    }

    public static Vector2 SeatCenter(int sides, int index)
    {
        if (index < 0 || index >= sides) throw new ArgumentOutOfRangeException(nameof(index));
        var distance = Apothem(sides) - (sides == 3 ? 4.4f : 4.1f);
        var angle = index * MathF.Tau / sides;
        return new Vector2(-MathF.Sin(angle), MathF.Cos(angle)) * distance;
    }

    /// <summary>
    /// Lateral half-width of one seat's sector at the given radial distance from the table
    /// center. The sector is the wedge between the two vertices of that seat's table edge, so
    /// room widens toward the edge: a row at radial r may reach r * tan(pi / sides) laterally
    /// before touching a neighbouring seat's sector.
    /// </summary>
    public static float SectorHalfWidth(int sides, float radial)
    {
        _ = Apothem(sides);
        if (!float.IsFinite(radial) || radial < 0) throw new ArgumentOutOfRangeException(nameof(radial));
        return radial * MathF.Tan(MathF.PI / sides);
    }

    /// <summary>Four separate piles behind the battlefield, clear of the central hand fan.</summary>
    public static Vector2 DockPosition(int sides, int slot)
    {
        if (slot is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(slot));
        var radial = Apothem(sides) - .98f;
        var angle = MathF.PI / sides;
        var lateral = (radial - .7f) * MathF.Tan(angle) - .7f - .4f / MathF.Cos(angle);
        // Triangle corners have spare width behind the battlefield; reclaim it for seat focus.
        if (sides == 3) lateral -= .65f;
        if (slot % 2 == 1) lateral -= 1.8f;
        return new Vector2(slot < 2 ? lateral : -lateral, radial);
    }

    public static float FieldHalfWidth(int sides, float offset)
    {
        var angle = MathF.PI / sides;
        return SectorHalfWidth(sides, SeatCenter(sides, 0).Y + offset) - .9f / MathF.Cos(angle);
    }

    /// <summary>Seat-local protected play area; the table itself never grows.</summary>
    public static Vector2[] BattlefieldOutline(int sides)
    {
        var halfDepth = BattlefieldDepth / 2;
        var near = FieldHalfWidth(sides, -halfDepth);
        var far = FieldHalfWidth(sides, halfDepth);
        return new[] { new Vector2(-near, -halfDepth), new Vector2(near, -halfDepth),
            new Vector2(far, halfDepth), new Vector2(-far, halfDepth) };
    }

    public static Vector2 FromSeatLocal(Vector2 center, Vector2 offset, float yaw) => center
        + new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw)) * offset.X
        + new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)) * offset.Y;

    public static float FitRectangle(int sides, Vector2 center, Vector2 halfSize, float inset, float yaw = 0)
    {
        var available = Apothem(sides) - inset;
        var scale = float.PositiveInfinity;
        for (var i = 0; i < sides; i++)
        {
            var angle = i * MathF.Tau / sides;
            var normal = new Vector2(-MathF.Sin(angle), MathF.Cos(angle));
            var right = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw));
            var outward = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
            var extent = Math.Abs(Vector2.Dot(normal, right)) * halfSize.X + Math.Abs(Vector2.Dot(normal, outward)) * halfSize.Y;
            if (extent > 0) scale = Math.Min(scale, (available - Vector2.Dot(center, normal)) / extent);
        }
        return Math.Max(0, scale);
    }

    public static bool Contains(int sides, Vector2 point, float inset = 0)
    {
        var apothem = Apothem(sides) - inset;
        for (var i = 0; i < sides; i++)
        {
            var angle = i * MathF.Tau / sides;
            if (Vector2.Dot(point, new Vector2(-MathF.Sin(angle), MathF.Cos(angle))) > apothem + .001f) return false;
        }
        return true;
    }
}
