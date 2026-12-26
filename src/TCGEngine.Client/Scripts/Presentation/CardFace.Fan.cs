// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A face in a fanned hand: everything a player must read without lifting the card - the start of its name, its cost,
/// its fighting values - stands inside the width the next card leaves visible (<see cref="HandFan"/>). On the board and
/// lifted the face is drawn as always.
/// </summary>
public partial class CardFace
{
    private (float Width, int Count, float Scale, int Index)? _fan;

    /// <summary>True while the face rests in the held fan (not lifted), whether or not a card lies over it.</summary>
    internal bool InHand => _fan is not null;

    /// <summary>True while the face rests in a fan with a card over its right side.</summary>
    internal bool Fanned => _fan is { } fan && fan.Index < fan.Count - 1;

    public void SetFan((float Width, int Count, float Scale, int Index)? fan)
    {
        if (fan is { } next && _fan is { } now && Math.Abs(next.Width - now.Width) < .5f && next.Count == now.Count
            && Math.Abs(next.Scale - now.Scale) < .001f && next.Index == now.Index) return;
        if (fan is null && _fan is null) return;
        _fan = fan;
        InvalidateLiveBadgeLayout();
        QueueRedraw();
    }

    /// <summary>The rightmost x (face units) a reader can see at height <paramref name="y"/>; the whole face out of a fan.</summary>
    internal float ReadableRight(float y) =>
        _fan is { } fan && HandFan.VisibleWidth(fan.Width, fan.Count, fan.Scale, fan.Index, y) is { } visible
            ? Math.Max(24, visible - 6) : RenderSize.X;

    /// <summary>The visible part of the face at height <paramref name="y"/>, in pixels from <paramref name="left"/>, at most <paramref name="width"/>.</summary>
    internal float ReadableWidth(float left, float y, float width) => Math.Min(width, ReadableRight(y) - left);
}
