// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Lists under a finger. What stands in a list and takes the pointer (a button, a panel) keeps a swipe to itself, so the
/// list rolled only where the finger met a gap between its rows. Here everything in a list hands the swipe on.
/// </summary>
internal static class TouchLists
{
    /// <summary>
    /// The settings every list shares: a tremble is no swipe, and only the keyboard's focus pulls the list along. A press
    /// focuses a row too, and a list that moved then slid the half-visible row away from under the pointer.
    /// </summary>
    internal static ScrollContainer Prepare(ScrollContainer scroll)
    {
        scroll.ScrollDeadzone = (int)CardTouchRule.Slop;
        scroll.FollowFocus = false;
        Viewport? viewport = null;
        void Follow(Control focused)
        {
            if (!Input.IsMouseButtonPressed(MouseButton.Left) && scroll.IsAncestorOf(focused)) scroll.EnsureControlVisible(focused);
        }
        scroll.TreeEntered += () => { viewport = scroll.GetViewport(); viewport.GuiFocusChanged += Follow; };
        scroll.TreeExiting += () => { if (viewport is not null) viewport.GuiFocusChanged -= Follow; viewport = null; };
        // A bar that can be grabbed without aiming.
        scroll.GetVScrollBar().CustomMinimumSize = new Vector2(12, 0);
        return scroll;
    }

    /// <summary>On a device with a touch screen: whatever enters a list from now on hands a swipe on to it.</summary>
    internal static void Attach(SceneTree tree)
    {
        if (DeviceUi.Touch) tree.NodeAdded += node => { if (node is Control control) Open(control); };
    }

    private static void Open(Control control)
    {
        if (control is ItemList list) { RollByFinger(list); return; }
        if (control.MouseFilter != Control.MouseFilterEnum.Stop || control is not (BaseButton or PanelContainer or Panel or ColorRect)) return;
        for (var above = control.GetParent(); above is Control parent; above = parent.GetParent())
        {
            // A button on a button would press both; the card tiles and rows see to their own steps.
            if (parent is BaseButton) return;
            if (parent is not ScrollContainer) continue;
            control.MouseFilter = Control.MouseFilterEnum.Pass;
            // A drop-down opens under the finger that only wanted to roll the page.
            if (control is OptionButton choice) choice.ActionMode = BaseButton.ActionModeEnum.Release;
            return;
        }
    }

    // The engine's plain list knows the wheel and its bar, but no finger.
    private static void RollByFinger(ItemList list) => list.GuiInput += input =>
    {
        if (input is InputEventScreenDrag drag && !list.GetViewport().GuiIsDragging()) list.GetVScrollBar().Value -= drag.Relative.Y;
    };
}
