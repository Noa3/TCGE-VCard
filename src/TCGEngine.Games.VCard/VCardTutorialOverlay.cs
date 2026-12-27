// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Games.VCard;

/// <summary>A rectangle in screen space. Deliberately not Godot's <c>Rect2</c>: the module may not reference the client.</summary>
public readonly record struct VCardRect(float X, float Y, float Width, float Height)
{
    /// <summary>The right edge.</summary>
    public float Right => X + Width;

    /// <summary>The bottom edge.</summary>
    public float Bottom => Y + Height;

    /// <summary>True when the two rectangles share any area.</summary>
    public bool Overlaps(VCardRect other) =>
        X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>Grows the rectangle by <paramref name="by"/> on every side.</summary>
    public VCardRect Inflate(float by) =>
        new(X - by, Y - by, Width + 2 * by, Height + 2 * by);

    /// <summary>Shrinks the rectangle until it lies inside <paramref name="bounds"/>.</summary>
    public VCardRect ClampTo(VCardRect bounds)
    {
        var width = Math.Min(Width, bounds.Width);
        var height = Math.Min(Height, bounds.Height);

        var x = Math.Clamp(X, bounds.X, bounds.Right - width);
        var y = Math.Clamp(Y, bounds.Y, bounds.Bottom - height);

        return new VCardRect(x, y, width, height);
    }

    /// <summary>
    /// The part of the rectangle inside <paramref name="bounds"/>. Unlike <see cref="ClampTo"/> it stays where the thing is: a hand
    /// card that hangs over the edge is lit and clicked where it is seen, not a hidden part's height above it.
    /// </summary>
    public VCardRect CropTo(VCardRect bounds)
    {
        if (!Overlaps(bounds)) return ClampTo(bounds);
        var x = Math.Max(X, bounds.X); var y = Math.Max(Y, bounds.Y);
        return new VCardRect(x, y, Math.Min(Right, bounds.Right) - x, Math.Min(Bottom, bounds.Bottom) - y);
    }

    /// <summary>True when the rectangle lies inside <paramref name="bounds"/>.</summary>
    public bool IsInside(VCardRect bounds) =>
        X >= bounds.X && Y >= bounds.Y && Right <= bounds.Right && Bottom <= bounds.Bottom;
}

/// <summary>
/// What the veil should look like for one step: where the light falls, where the panel goes, and where a
/// click still reaches the board.
/// </summary>
/// <param name="Holes">The lit areas. A list, because a step can point at two disjoint things.</param>
/// <param name="Panel">Where the explanation sits. Never over a hole.</param>
/// <param name="ClickThrough">The lit areas that also accept input.</param>
/// <param name="MissingAnchors">
/// Anchors the board could not supply a rectangle for. Reported rather than swallowed: a missing anchor is
/// a board that has not been finished, not a tutorial that should quietly point nowhere.
/// </param>
public sealed record VCardOverlayPlan(
    IReadOnlyList<VCardRect> Holes,
    VCardRect Panel,
    IReadOnlyList<VCardRect> ClickThrough,
    IReadOnlyList<string> MissingAnchors);

/// <summary>
/// The geometry and the interaction policy of the tutorial's dark veil.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this is C# in the module and not a Godot scene.</b> Where the light falls, whether the panel
/// covers it, and whether a click passes through are decisions with wrong answers that a test can name. A
/// scene can only be judged by running it and looking at a picture (headless gamescope does that here; an
/// earlier version of this note said Godot could not be started, which was never measured and was wrong), so
/// the part that can be checked by a unit test is kept where it can be, and the scene is left as a thin adapter
/// that draws the plan this returns. That is the difference between "the overlay is implemented" and "the
/// overlay is written down".
/// </para>
/// <para>
/// <b>Holes are a list, not a circle.</b> Step "read-power-level" points at the Power Level and the Active
/// Spot at the same time; step "element-bonus" at the Mascot and the Power Level. One circle cannot cover
/// two disjoint rectangles, and a single big one would light half the board and teach nothing.
/// </para>
/// <para>
/// <b>Input passes through only where the step asks for it.</b> During an Act step the veil lets a click reach
/// what the step lights - the card in the hand and the spot it goes to - and swallows everything else; that is
/// what "look here, do this" means without locking the player out. An Event step that waits for the round to
/// move on lights the button that ends the turn, so it passes its lit areas through as well. A Read step passes
/// nothing through: the veil is a page, and the next page is a button on the panel.
/// </para>
/// </remarks>
public static class VCardTutorialOverlay
{
    /// <summary>How far the lit area extends beyond the control, so it does not look clipped.</summary>
    public const float HoleMargin = 8f;

    /// <summary>Gap between a hole and the panel.</summary>
    public const float PanelGap = 16f;

    /// <summary>
    /// Builds the plan for one step.
    /// </summary>
    /// <param name="step">The step being shown.</param>
    /// <param name="rectOf">The board's lookup: resolved anchor name to its current screen rectangle.</param>
    /// <param name="viewport">The usable area.</param>
    /// <param name="panelSize">How much room the explanation needs.</param>
    /// <param name="keepClear">Something else on the screen the panel leaves free while there is another place for it.</param>
    /// <param name="above">Try the place above the lit areas first: a hand card is read beside it, and what is read needs a side.</param>
    public static VCardOverlayPlan Plan(
        VCardTutorialStep step,
        Func<string, VCardRect?> rectOf,
        VCardRect viewport,
        (float Width, float Height) panelSize,
        VCardRect? keepClear = null,
        bool above = false)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(rectOf);

        var lit = new List<(string Anchor, VCardRect Rect)>();
        var missing = new List<string>();

        // The board is asked for the anchors already resolved to seats; this method knows nothing about
        // who is playing, which is what keeps the geometry independent of the seating.
        foreach (var anchor in step.Anchors)
        {
            if (rectOf(anchor) is { } rect)
                lit.Add((anchor, rect.Inflate(HoleMargin).CropTo(viewport)));
            else
                missing.Add(anchor);
        }

        var holes = lit.Select(entry => entry.Rect).ToList();
        var panel = PlacePanel(viewport, holes, panelSize, keepClear, above);

        // A Read step lets nothing through: it is a page. An Act or Event step lets input through every lit
        // area and nowhere else. A first version passed only the anchor that proves the act happened - the
        // Active Spot - but a card is played by pointing at it in the hand first, so that veil locked the
        // learner out of the very move it asked for (found when the lesson was first built on the table). The
        // rectangles are the lit ones by construction (taken from the same list), so a missing anchor cannot
        // shift a click onto the wrong hole.
        var clickThrough = step.Kind is VCardTutorialKind.Act or VCardTutorialKind.Event
            ? lit.Select(entry => entry.Rect).ToList()
            : [];

        return new VCardOverlayPlan(holes, panel, clickThrough, missing);
    }

    /// <summary>
    /// Places the panel in the first free band - right, left, below, above - and falls back to the bottom
    /// edge when nothing is free.
    /// </summary>
    /// <remarks>
    /// <b>Never over a hole.</b> An explanation that covers the thing it explains is the one failure mode a
    /// tutorial cannot recover from, because the player cannot look back at what was highlighted. The
    /// fallback keeps the panel inside the viewport even then, so it is readable; the hole is simply more
    /// important than the panel's preferred side.
    /// </remarks>
    private static VCardRect PlacePanel(
        VCardRect viewport,
        IReadOnlyList<VCardRect> holes,
        (float Width, float Height) panelSize,
        VCardRect? keepClear,
        bool above)
    {
        var width = Math.Min(panelSize.Width, viewport.Width);
        var height = Math.Min(panelSize.Height, viewport.Height);

        // The lit area's bounding box, so the panel is placed against all holes at once.
        var lit = holes.Count == 0
            ? new VCardRect(viewport.X, viewport.Y, 0, 0)
            : new VCardRect(
                holes.Min(hole => hole.X),
                holes.Min(hole => hole.Y),
                holes.Max(hole => hole.Right) - holes.Min(hole => hole.X),
                holes.Max(hole => hole.Bottom) - holes.Min(hole => hole.Y));

        VCardRect[] candidates =
        [
            new(lit.Right + PanelGap, lit.Y, width, height),
            new(lit.X - PanelGap - width, lit.Y, width, height),
            new(lit.X, lit.Bottom + PanelGap, width, height),
            new(lit.X, lit.Y - PanelGap - height, width, height),
        ];
        if (above) candidates = [candidates[3], .. candidates[..3]];

        // A step that lights things all over the table (the waiting combat step: both Active Spots, the score
        // and the button that ends the turn) leaves no free band beside its bounding box. The panel then takes
        // the first free place along the viewport's edges: the corners, then the middle of each edge.
        var left = viewport.X;
        var right = viewport.Right - width;
        var top = viewport.Y;
        var bottom = viewport.Bottom - height;
        var middleX = viewport.X + (viewport.Width - width) / 2;
        var middleY = viewport.Y + (viewport.Height - height) / 2;
        VCardRect[] edges =
        [
            new(left, top, width, height), new(right, top, width, height),
            new(left, bottom, width, height), new(right, bottom, width, height),
            new(middleX, top, width, height), new(middleX, bottom, width, height),
            new(left, middleY, width, height), new(right, middleY, width, height),
        ];

        var places = candidates.Where(candidate => candidate.IsInside(viewport)).Concat(edges)
            .Where(candidate => !holes.Any(hole => hole.Overlaps(candidate))).ToList();
        // Leaving the other thing free is a wish, leaving the lit areas free is not.
        var free = places.Where(place => keepClear is not { } clear || !clear.Overlaps(place)).Concat(places).ToList();
        if (free.Count > 0) return free[0];

        // Nothing fit: bottom edge, clamped, and the caller still gets a readable panel.
        return new VCardRect(viewport.X, viewport.Bottom - height, width, height).ClampTo(viewport);
    }
}
