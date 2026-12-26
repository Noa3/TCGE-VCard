// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Turns a tutor's raw step index into the step number a player's screen may show.
/// </summary>
/// <remarks>
/// <para>
/// <b>The fix for "Step 6 of 5".</b> <see cref="TCGEngine.Bots.TutorialBot"/>'s finished hint
/// carries a <c>StepIndex</c> equal to the lesson's step count - one past the last real step, by
/// design, so other code can tell "finished" from "on the last step"
/// (<see cref="TCGEngine.Bots.TutorialBot.StepIndex"/> relies on exactly this). Every place that
/// turns an index into a step NUMBER adds one on top ("{0}. " in the step heading, the native
/// check's own "step={0}/{1}"), so a raw index equal to the step count read as one past the last
/// step there too - "Schritt 6 von 5". Clamping the index here, once, keeps every "+1" downstream
/// correct without having to find and fix each of them.
/// </para>
/// <para>
/// <b>Pure on purpose.</b> This is the one piece of the counter fix that a managed test can check
/// without a Godot tree: <see cref="DisplayIndex"/> takes two numbers and returns one, and the
/// property it has to keep - the resulting step number never exceeds the lesson's own length - is
/// exactly what the bug broke.
/// </para>
/// </remarks>
public static class TutorialDisplay
{
    /// <summary>
    /// The step index a player's screen may show, clamped to the lesson's own range.
    /// </summary>
    /// <param name="stepIndex">The hint's raw step index (may equal <paramref name="totalSteps"/> when the lesson is finished).</param>
    /// <param name="totalSteps">How many steps the lesson has.</param>
    public static int DisplayIndex(int stepIndex, int totalSteps) =>
        totalSteps <= 0 ? 0 : Math.Min(stepIndex, totalSteps - 1);
}
