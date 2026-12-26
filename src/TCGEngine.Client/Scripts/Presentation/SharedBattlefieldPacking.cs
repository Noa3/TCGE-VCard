// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Numerics;

namespace TCGEngine.Client.Presentation;

public readonly record struct SharedBattlefieldGrid(int Columns, int Rows, float Scale);

/// <summary>One parallel row of the trapezoid: how many card slots and where, relative to the
/// seat center (positive offset = toward the owning player's table edge, where the sector
/// between the neighbouring seats is widest).</summary>
public readonly record struct SharedBattlefieldRowPlan(int Capacity, float Offset);

/// <summary>
/// A seat-aware trapezoidal battlefield: uniformly scaled cards on parallel rows whose
/// lateral capacity follows the physical sector wedge of the seat. Rows run outward to
/// inward (index 0 = row nearest the owner's edge). Positions are seat-local (lateral X,
/// radial offset Y relative to the seat center) and only for the cards actually placed —
/// never the cards' identities, which the caller keeps.
/// </summary>
public sealed record SharedBattlefieldTrapezoid(float Scale, IReadOnlyList<SharedBattlefieldRowPlan> Rows,
    IReadOnlyList<Vector2> Positions);

/// <summary>Maximizes non-overlapping card size inside the public field and physical table.</summary>
public static class SharedBattlefieldPacking
{
    public const float Pitch = 2.05f;

    public static SharedBattlefieldGrid Select(int count, float width, float depth, int seats, Vector2 center, float yaw)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (!float.IsFinite(width) || width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (!float.IsFinite(depth) || depth <= 0) throw new ArgumentOutOfRangeException(nameof(depth));
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y)) throw new ArgumentOutOfRangeException(nameof(center));
        if (!float.IsFinite(yaw)) throw new ArgumentOutOfRangeException(nameof(yaw));
        _ = TableGeometry.Apothem(seats);
        var best = default(SharedBattlefieldGrid);
        for (var columns = 1; columns <= count; columns++)
        {
            // Width only decreases from here; no later grid can improve the current scale.
            if (best.Columns > 0 && width / (columns * Pitch) <= best.Scale) break;
            var rows = 1 + (count - 1) / columns;
            var scale = Math.Min(1.1f, Math.Min(width / (columns * Pitch), depth / (rows * Pitch)));
            scale = Math.Min(scale, TableGeometry.FitRectangle(seats, center,
                new Vector2((columns - 1) * Pitch / 2 + .91f, (rows - 1) * Pitch / 2 + .91f), .95f, yaw));
            // Ascending columns preserve a stable deterministic choice on equal-size grids.
            if (columns == 1 || scale > best.Scale + .000001f) best = new(columns, rows, scale);
            if (columns == count) break;
        }
        return best;
    }

    /// <summary>Conservative side-dock pile half extent (pile face + its label margin).</summary>
    public const float DockPileExtent = 1.0f;

    private const float CardHalfExtent = .91f;

    /// <summary>
    /// Packs cards on wider outward / narrower inward rows inside the seat's physical sector,
    /// with the same printed card extent, table inset and depth band as the legacy rectangle.
    /// No overall table growth and no second camera model: the packing simply reclaims strip
    /// space the fixed rectangle leaves between its edge and the sector wedge. Row capacities
    /// keep a full card pitch of lateral clearance against the side-dock piles, and every card
    /// corner stays inside the public table polygon. Optional outward affinity moves preferred
    /// cards (e.g. land types from public card data) into outer bands. Sparse mixed fields may
    /// add a second row with at most a 0.5 percent scale reduction; dense layouts keep their
    /// selected scale and capacities. Within each row the input order is preserved.
    /// </summary>
    public static SharedBattlefieldTrapezoid SelectRows(int count, int seats, Vector2 center, float yaw,
        IReadOnlyList<bool>? preferOutward = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y)) throw new ArgumentOutOfRangeException(nameof(center));
        if (!float.IsFinite(yaw)) throw new ArgumentOutOfRangeException(nameof(yaw));
        _ = TableGeometry.Apothem(seats);
        if (preferOutward is not null && preferOutward.Count != count)
            throw new ArgumentException("The outward affinity list must have one entry per card.", nameof(preferOutward));
        if (count == 0) return new(1f, Array.Empty<SharedBattlefieldRowPlan>(), Array.Empty<Vector2>());

        var seatDistance = Vector2.Dot(center, new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)));

        // Same depth convention as Select: rows times pitch must fit the battlefield depth band.
        SharedBattlefieldTrapezoid? best = null;
        for (var rows = 1; rows <= count; rows++)
        {
            var depthCap = TableGeometry.BattlefieldDepth / (rows * Pitch);
            // Deeper row counts only lower the scale ceiling; no later grid can beat the incumbent.
            if (best is { } incumbent && depthCap <= incumbent.Scale + .000001f) break;
            var hi = Math.Min(1.1f, depthCap);
            if (hi <= 0) break;
            var lo = .0001f;
            for (var step = 0; step < 45; step++)
            {
                var mid = (lo + hi) / 2;
                if (Capacity(rows, mid, seats, center, yaw, seatDistance) >= count) lo = mid;
                else hi = mid;
            }
            if (best is not { } current || lo > current.Scale + .000001f) best = Build(rows, lo, count, seats, center, yaw, seatDistance, preferOutward);
        }
        var result = best ?? throw new InvalidOperationException("No row layout satisfied the card count.");
        if (preferOutward is not null && result.Rows.Count == 1)
        {
            var preferred = preferOutward.Count(value => value);
            var scale = Math.Min(result.Scale, TableGeometry.BattlefieldDepth / (2 * Pitch));
            // Reclaim sparse-field depth with a strictly bounded sub-percent scale change.
            if (preferred > 0 && preferred < count && scale >= result.Scale * .995f
                && Capacity(2, scale, seats, center, yaw, seatDistance) >= count)
            {
                var candidate = Build(2, scale, count, seats, center, yaw, seatDistance, preferOutward);
                if (BandBoundary(candidate.Rows, preferred, count) > 0) return candidate;
            }
        }
        return result;
    }

    private static int Capacity(int rows, float scale, int seats, Vector2 center, float yaw, float seatDistance)
    {
        var pitch = Pitch * scale;
        var total = 0;
        for (var i = 0; i < rows; i++)
        {
            var offset = ((rows - 1) * .5f - i) * pitch;
            var cap = LateralCap(seats, center, yaw, offset, scale);
            if (cap > 0) total += (int)MathF.Floor(2f * cap / pitch) + 1;
        }
        return total;
    }

    /// <summary>Largest lateral offset for a card center on the row at the given offset from the
    /// seat center whose corners fit the public table polygon, honouring the side-dock pile
    /// clearance.</summary>
    private static float LateralCap(int seats, Vector2 center, float yaw, float offset, float scale)
    {
        var outward = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
        var anchor = center + outward * offset;
        var radial = Vector2.Dot(anchor, outward);
        var cardHalf = CardHalfExtent * scale;
        // Protect the whole card, including a tapped pose, from the neighbouring seat.
        // Testing only its centre against the wedge lets corner cards cross the boundary.
        var angle = MathF.PI / seats;
        var wedge = (radial - cardHalf) * MathF.Tan(angle) - cardHalf - 1.15f / MathF.Cos(angle);
        if (wedge < 0) return 0;
        var apothem = TableGeometry.Apothem(seats);
        var right = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw));
        if (!FitCorners(seats, anchor, cardHalf, yaw)) return 0;
        var cap = wedge;
        for (var i = 0; i < seats; i++)
        {
            var a = i * MathF.Tau / seats;
            var normal = new Vector2(-MathF.Sin(a), MathF.Cos(a));
            var lateral = MathF.Abs(Vector2.Dot(normal, right));
            var room = apothem - .95f - Vector2.Dot(anchor, normal)
                - cardHalf * (lateral + MathF.Abs(Vector2.Dot(normal, outward)));
            if (room < 0) return 0;
            if (lateral > .00001f) cap = Math.Min(cap, room / lateral);
        }
        return Math.Max(0, cap);
    }

    private static bool FitCorners(int seats, Vector2 point, float cardHalf, float yaw) =>
        TableGeometry.FitRectangle(seats, point, new Vector2(cardHalf, cardHalf), .95f, yaw) >= 1f;

    private static SharedBattlefieldTrapezoid Build(int rows, float scale, int count, int seats, Vector2 center,
        float yaw, float seatDistance, IReadOnlyList<bool>? preferOutward)
    {
        var pitch = Pitch * scale;
        var plans = new List<SharedBattlefieldRowPlan>(rows);
        for (var i = 0; i < rows; i++)
        {
            var offset = ((rows - 1) * .5f - i) * pitch;
            var cap = LateralCap(seats, center, yaw, offset, scale);
            plans.Add(new(cap > 0 ? (int)MathF.Floor(2f * cap / pitch) + 1 : 0, offset));
        }

        // Prefer distinct outward/inward bands when both groups fit at the chosen readable scale.
        // Dense or unbalanced fields retain the original fill rather than sacrificing card size.
        var order = Enumerable.Range(0, count).OrderByDescending(i => preferOutward is not null && preferOutward[i]).ToArray();
        var slots = new List<Vector2>(count);
        var preferred = preferOutward?.Count(value => value) ?? 0;
        var boundary = BandBoundary(plans, preferred, count);
        if (boundary > 0)
        {
            Fill(plans.Take(boundary), preferred);
            Fill(plans.Skip(boundary), count - preferred);
        }
        else Fill(plans, count);
        // Report one position per input item, so the caller maps cards without reordering them.
        var positions = new Vector2[count];
        for (var k = 0; k < count; k++) positions[order[k]] = slots[k];
        return new(scale, plans, positions);

        void Fill(IEnumerable<SharedBattlefieldRowPlan> band, int remaining)
        {
            foreach (var plan in band)
            {
                var take = Math.Min(plan.Capacity, remaining);
                for (var slot = 0; slot < take; slot++)
                    slots.Add(new Vector2((slot - (take - 1) * .5f) * pitch, plan.Offset));
                remaining -= take;
            }
        }
    }

    private static int BandBoundary(IReadOnlyList<SharedBattlefieldRowPlan> plans, int preferred, int count)
    {
        if (preferred <= 0 || preferred >= count) return -1;
        var total = plans.Sum(plan => plan.Capacity);
        var outward = 0;
        for (var split = 1; split < plans.Count; split++)
        {
            outward += plans[split - 1].Capacity;
            if (outward >= preferred && total - outward >= count - preferred) return split;
        }
        return -1;
    }
}
