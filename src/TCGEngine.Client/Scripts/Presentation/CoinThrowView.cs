// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A table's own way of showing a coin throw, in the table's 3D world, in place of the stage's flat coin. The stage keeps the
/// queue, the clock, the caption and the fade; the view poses the coins for the time it is told and draws what belongs on top
/// of them (the words of the result).
/// </summary>
/// <remarks>
/// A view only shows what the outcome already holds and never delays anything: the stage steps it with its own clock, a click
/// or key makes the stage jump to the end of the throw, and reduced motion asks for the still, finished picture.
/// </remarks>
public interface ICoinThrowView
{
    /// <summary>Whether this view shows the outcome (a throw of coins, with a table to show them on).</summary>
    bool Handles(RandomOutcomeView outcome);

    /// <summary>The throw's timing before it begins: when each coin is let go and comes to rest.</summary>
    OutcomeLayout Layout(RandomOutcomeView outcome);

    /// <summary>The throw comes onto the table now; returns the layout it will run by (timing may move a little to meet a beat).</summary>
    OutcomeLayout Begin(RandomOutcomeView outcome, OutcomeLayout layout);

    /// <summary>Poses the coins <paramref name="time"/> seconds into the throw; <paramref name="opacity"/> is the stage's fade (1 while it is shown).</summary>
    void Update(OutcomeLayout layout, double time, float opacity, bool reducedMotion);

    /// <summary>The throw has left the table: hides everything of it.</summary>
    void End();

    /// <summary>Where the coins lie, in the stage's coordinates.</summary>
    IReadOnlyList<Rect2> Landing(OutcomeLayout layout);

    /// <summary>The words of the result at rest, in the stage's coordinates (empty before the coins land).</summary>
    IReadOnlyList<Rect2> Words(Control stage, OutcomeLayout layout);

    /// <summary>Draws the words of the result on the stage.</summary>
    void Draw(Control stage, OutcomeLayout layout, double time, float opacity, bool reducedMotion);
}
