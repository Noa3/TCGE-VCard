// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Lets a player move a window by any free part of it, with the mouse or a finger. Buttons keep their own presses, and a
/// short bar at the top edge shows that the window can be held.
/// </summary>
internal sealed class WindowDrag
{
    private readonly Control _window;
    private readonly Action<Vector2> _moveBy;
    private readonly Func<Vector2, bool>? _reserved;
    private Vector2? _held;

    /// <param name="window">The panel that takes the pointer; what lies on it passes its free areas on.</param>
    /// <param name="moveBy">Moves the window by a distance on the screen that already keeps it inside.</param>
    /// <param name="reserved">Points that belong to something else, as a text that scrolls under the finger.</param>
    internal static void Attach(Control window, Action<Vector2> moveBy, Func<Vector2, bool>? reserved = null)
    {
        var drag = new WindowDrag(window, moveBy, reserved);
        window.MouseDefaultCursorShape = Control.CursorShape.Move;
        window.GuiInput += drag.Input;
        window.VisibilityChanged += () => drag._held = null;
        window.Draw += drag.DrawGrip;
    }

    private WindowDrag(Control window, Action<Vector2> moveBy, Func<Vector2, bool>? reserved) =>
        (_window, _moveBy, _reserved) = (window, moveBy, reserved);

    private void Input(InputEvent input)
    {
        // The viewport's pointer, not the event's local one: the window moves under it.
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } press)
        {
            _held = press.Pressed && _reserved?.Invoke(press.GlobalPosition) != true ? press.GlobalPosition : null;
            return;
        }
        if (input is not InputEventMouseMotion motion || _held is not { } from) return;
        if ((motion.ButtonMask & MouseButtonMask.Left) == 0) { _held = null; return; }
        var by = WindowDragRule.Inside(ToRect(_window.GetGlobalRect()), motion.GlobalPosition.X - from.X, motion.GlobalPosition.Y - from.Y,
            ToRect(_window.GetViewportRect()));
        // Only what was really moved is used up: at the screen's edge the window waits until the pointer is back at its grip.
        _held = from + new Vector2(by.X, by.Y);
        if (by != (0, 0)) _moveBy(new Vector2(by.X, by.Y));
        _window.AcceptEvent();
    }

    private static (float X, float Y, float Width, float Height) ToRect(Rect2 rect) => (rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y);

    private void DrawGrip()
    {
        var middle = _window.Size.X / 2;
        _window.DrawLine(new Vector2(middle - 24, 7), new Vector2(middle + 24, 7), UiLook.Colors.Text with { A = .45f }, 3, true);
    }
}
