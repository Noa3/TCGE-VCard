// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The hand and the plaques of the left column (a game's extra plaques) share the bottom of the screen without overlap.
/// </summary>
/// <remarks>
/// A plaque that reaches down into the hand strip (on a shared table both stand in the bottom-left corner; in a duel the
/// avatars move to the bottom edge when a tall plaque fills the column) pushes the hand's left edge to its right.
/// The hand lays its fan out inside its own rectangle, so a real six- or seven-card hand then starts beside the plaque
/// instead of under it. Where no plaque reaches the hand strip the hand keeps its authored edge exactly.
/// </remarks>
public partial class MatchScreen
{
    /// <summary>The plaques a game's table variants stand beside the board (none in a game without them).</summary>
    private IEnumerable<Control?> VariantPlaques()
    {
        yield break;
    }
    private const float PlaqueHandGap = 12;

    /// <summary>How far the hand's left edge is pushed right of its authored place for the plaques (0 when none is in the way).</summary>
    private float _handPlaqueShift;

    private void ReserveHandBesidePlaques()
    {
        ReserveBoardBesidePlaques(); // the duel's battlefield rows (MatchScreen.PlaqueBoard.cs)
        if (_hand is null || !IsInstanceValid(_hand)) return;
        // The authored left edge (the duel's stone inset included), without the shift given here before.
        var authored = _hand.OffsetLeft - _handPlaqueShift;
        var strip = _hand.GetRect().Position.Y;
        var left = authored;
        foreach (var plaque in VariantPlaques())
        {
            if (plaque is null || !IsInstanceValid(plaque) || !plaque.Visible) continue;
            var rect = plaque.GetRect();
            if (rect.End.Y > strip) left = Math.Max(left, rect.End.X + PlaqueHandGap);
        }
        var shift = left - authored;
        if (Math.Abs(shift - _handPlaqueShift) < .5f) return;
        _handPlaqueShift = shift;
        _hand.OffsetLeft = authored + shift;
    }
}
