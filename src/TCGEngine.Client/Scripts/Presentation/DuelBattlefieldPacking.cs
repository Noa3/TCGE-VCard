// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

public readonly record struct BattlefieldGrid(int Columns, int Rows, float Scale);

/// <summary>Fits distinct card bodies to the existing duel lanes; never merges game instances.</summary>
public static class DuelBattlefieldPacking
{
    public const float Width = 13.5f;
    public const float ColumnPitch = 1.9f;
    public const float RowPitch = 2.1f;
    public const float MaximumScale = 1.45f;
    public const float NearDepth = 3.4f;
    public const float FarDepth = 4f;

    public static BattlefieldGrid Build(int count, bool farSide = false)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        if (count == 0) return new BattlefieldGrid(1, 0, MaximumScale);
        var depth = farSide ? FarDepth : NearDepth;
        var best = new BattlefieldGrid(1, count, 0);
        for (var columns = 1; ;)
        {
            var rows = (count - 1) / columns + 1;
            var scale = Math.Min(MaximumScale, Math.Min(Width / (columns * ColumnPitch), depth / (rows * RowPitch)));
            if (scale > best.Scale) best = new BattlefieldGrid(columns, rows, scale);
            if (rows == 1) return best;
            // With the same row count, extra columns only reduce the width-limited scale.
            // Jump to the next ceiling-division bucket: O(sqrt(count)), without overflow at int.MaxValue.
            columns = (count - 1) / (rows - 1) + 1;
        }
    }
}
