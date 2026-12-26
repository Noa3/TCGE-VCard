// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class HandController
{
    private bool _keyboardInspecting;

    private void CancelKeyboardInspection()
    {
        if (!_keyboardInspecting) return;
        _keyboardInspecting = false; _hover = null;
        Preview?.Invoke(null); LayoutCards();
    }

    private bool InspectKeyboard(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true } key
            || key.Keycode is not (Key.Left or Key.Right or Key.Home or Key.End)
            || _pressed.HasValue || key.CtrlPressed || key.AltPressed || key.MetaPressed || key.ShiftPressed)
            return false;
        var authorized = _order.Where(id => _faces[id].Revealed && _faces[id].Card is not null).ToArray();
        if (authorized.Length == 0) { CancelKeyboardInspection(); AcceptEvent(); return true; }
        var current = _hover is { } hover ? Array.IndexOf(authorized, hover) : -1;
        var index = key.Keycode switch {
            Key.Home => 0, Key.End => authorized.Length - 1,
            Key.Left => current < 0 ? authorized.Length - 1 : Math.Max(0, current - 1),
            _ => Math.Min(authorized.Length - 1, current + 1),
        };
        // Inspection is local only. Enter/chat and Space/confirmation retain their existing owners.
        _keyboardInspecting = true; _hover = authorized[index];
        LayoutCards(); Preview?.Invoke(_faces[authorized[index]].Card); AcceptEvent(); return true;
    }
}
