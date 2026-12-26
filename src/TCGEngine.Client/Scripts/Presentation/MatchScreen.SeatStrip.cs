// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private const float FocusedSeatStripGap = 8;

    private Vector2 FocusedSeatStripSize()
    {
        var size = Vector2.Zero;
        var count = 0;
        for (var i = 0; i < _seats.Count; i++)
        {
            if (!_seatPanels.TryGetValue(_seats[i].Player, out var panel)) continue;
            size.X += panel.Size.X;
            size.Y = Math.Max(size.Y, panel.Size.Y);
            count++;
        }
        if (count > 1) size.X += (count - 1) * FocusedSeatStripGap;
        return size;
    }
}
