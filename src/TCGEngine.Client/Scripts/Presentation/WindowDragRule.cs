// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>How far a window may follow the pointer (no Godot types, so it is tested without the engine).</summary>
public static class WindowDragRule
{
    /// <summary>The part of a wished move that keeps the window on the screen; one larger than the screen stays at its start.</summary>
    public static (float X, float Y) Inside((float X, float Y, float Width, float Height) window, float x, float y,
        (float X, float Y, float Width, float Height) screen) =>
        (Along(window.X, window.Width, x, screen.X, screen.Width), Along(window.Y, window.Height, y, screen.Y, screen.Height));

    private static float Along(float start, float length, float by, float screen, float room) =>
        Math.Clamp(start + by, screen, Math.Max(screen, screen + room - length)) - start;
}
