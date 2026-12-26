// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardImageDialog
{
    private Viewport? _focusViewport;
    private WeakReference<Control>? _screenFocus;
    private Button _safeFocus = null!;

    private void InitializeKeyboardFocus(Button close)
    {
        _safeFocus = close;
        _focusViewport = GetViewport();
        RememberScreenFocus(_focusViewport.GuiGetFocusOwner());
        _focusViewport.GuiFocusChanged += RememberScreenFocus;
        close.GrabFocus();
    }

    private void RememberScreenFocus(Control? control)
    {
        if (CanInteract && control is not null && !IsAncestorOf(control))
            _screenFocus = new WeakReference<Control>(control);
    }

    private void FocusDetails()
    {
        if (CanInteract && _safeFocus is not null) _safeFocus.GrabFocus();
    }

    private void RestoreScreenFocus()
    {
        var owner = _focusViewport?.GuiGetFocusOwner();
        // Do not steal focus from a newer overlay or another screen.
        if (owner is not null && !IsAncestorOf(owner)) return;
        if (_screenFocus is not null && _screenFocus.TryGetTarget(out var control)
            && IsInstanceValid(control) && control.IsInsideTree() && !control.IsQueuedForDeletion()
            && control.IsVisibleInTree() && control.FocusMode != FocusModeEnum.None
            && control is not BaseButton { Disabled: true })
            control.GrabFocus();
    }

    private void RetireKeyboardFocus()
    {
        if (_focusViewport is null) return;
        _focusViewport.GuiFocusChanged -= RememberScreenFocus;
        RestoreScreenFocus();
        _focusViewport = null;
        _screenFocus = null;
    }

    public override void _Input(InputEvent input)
    {
        if (!CanInteract || _center is null || !_center.IsVisibleInTree() || input is not InputEventKey key) return;
        var owner = GetViewport().GuiGetFocusOwner();
        if (owner is null || !IsAncestorOf(owner) || owner is BaseButton { Disabled: true }) FocusDetails();
        if (key.Keycode == Key.Escape)
        {
            if (key.Pressed && !key.Echo)
            {
                if (_background.Visible && IsRunning) Background();
                else Close();
            }
        }
        else if (key.Keycode is Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down)
        {
            if (key.Pressed)
            {
                var actions = _center.FindChildren("*", "Button", true, false).OfType<Button>()
                    .Where(button => button.IsVisibleInTree() && !button.Disabled && !button.IsQueuedForDeletion()
                        && button.FocusMode == FocusModeEnum.All).ToArray();
                if (actions.Length > 0)
                {
                    var current = Array.IndexOf(actions, GetViewport().GuiGetFocusOwner());
                    var backwards = key.Keycode is Key.Left or Key.Up || key.Keycode == Key.Tab && key.ShiftPressed;
                    var next = current < 0 ? backwards ? actions.Length - 1 : 0
                        : (current + (backwards ? actions.Length - 1 : 1)) % actions.Length;
                    actions[next].GrabFocus();
                }
            }
        }
        else if (key.Keycode is Key.Pageup or Key.Pagedown or Key.Home or Key.End)
        {
            if (key.Pressed) ScrollDetails(key.Keycode);
        }
        else if (key.Keycode is Key.Enter or Key.KpEnter or Key.Space)
        {
            // Let Godot activate the focused modal button, including its release event.
            return;
        }
        // Modal details contain actions, not text entry or match shortcuts.
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (CanInteract && _center is not null && _center.IsVisibleInTree())
            GetViewport().SetInputAsHandled();
    }
}
