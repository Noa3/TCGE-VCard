// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The geometry of the held fan: how far apart the cards stand, how they tilt and sink, and how much of each card the
/// next one leaves visible. Pure, so a test can measure it; <see cref="HandController"/> lays its cards out with it.
/// </summary>
public static class HandFan
{
    /// <summary>The face in its own units (<c>CardFace.FaceSize</c>) and the point it turns about (bottom centre).</summary>
    public const float FaceWidth = 240, FaceHeight = 336, PivotX = 120, PivotY = 336;

    /// <summary>The widest step at the default size, the clearance kept for the turned corners, the tilt of the outer cards.</summary>
    public const float BaseStep = 150, Clearance = 48, Tilt = .09f, DefaultScale = .70f;

    /// <summary>The distance in screen pixels between two neighbouring cards of a fan <paramref name="width"/> wide.</summary>
    public static float Step(float width, int count, float scale) =>
        Math.Min(BaseStep * scale / DefaultScale, Math.Max(0, (width - FaceWidth * scale - Clearance) / Math.Max(1, count - 1)));

    /// <summary>Where a card stands in the fan, -1 (left) to 1 (right).</summary>
    public static float Spread(int index, int count) => count < 2 ? 0 : (index / (float)(count - 1) - .5f) * 2;

    public static float Angle(int index, int count) => Spread(index, count) * Tilt;

    /// <summary>How far a card sinks below the fan's top edge, in screen pixels.</summary>
    public static float Sink(int index, int count) => 12 + Spread(index, count) * Spread(index, count) * 16;

    /// <summary>
    /// How much of card <paramref name="index"/> the next card leaves visible at the face's height <paramref name="y"/>, in
    /// the face's own units measured from its left edge; null for the last card, which nothing covers. Worked out from the
    /// two cards' real transforms: the next card's left edge, carried into this card's frame.
    /// </summary>
    public static float? VisibleWidth(float width, int count, float scale, int index, float y)
    {
        if (count < 2 || index < 0 || index >= count - 1 || scale <= 0) return null;
        var turn = Angle(index + 1, count) - Angle(index, count);
        var own = Angle(index, count);
        // The offset between the two cards' origins in screen pixels, turned back into this card's frame.
        var dx = Step(width, count, scale); var dy = Sink(index + 1, count) - Sink(index, count);
        var ox = (dx * MathF.Cos(-own) - dy * MathF.Sin(-own)) / scale;
        var oy = (dx * MathF.Sin(-own) + dy * MathF.Cos(-own)) / scale;
        // The next card's left edge: local (0, t), turned by the difference of the tilts about its pivot.
        var cos = MathF.Cos(turn); var sin = MathF.Sin(turn);
        var t = PivotY + (y - PivotY - oy + PivotX * sin) / cos;
        var x = -PivotX * cos - (t - PivotY) * sin + ox + PivotX;
        return Math.Clamp(x, 0, FaceWidth);
    }
}
