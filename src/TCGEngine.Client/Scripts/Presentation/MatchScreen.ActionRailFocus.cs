// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private bool _actionFocusLayoutQueued;

    public async void OnActionRailLayoutChanged()
    {
        if (_actionFocusLayoutQueued || !IsInsideTree() || IsQueuedForDeletion()) return;
        _actionFocusLayoutQueued = true;
        var tree = GetTree();
        // FollowFocus handles a new focus, not a retained focus after wrapping/resize.
        // Let the containers finish their deferred layout before reading current bounds.
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        _actionFocusLayoutQueued = false;
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || !IsVisibleInTree()) return;
        var scroll = GetNode<ScrollContainer>("Rail/Content/Scroll");
        var focus = GetViewport().GuiGetFocusOwner();
        // Resolve the live owner now: a new snapshot or a user focus change revokes the old target.
        if (focus is not Button { Disabled: false } || !IsInstanceValid(focus)
            || !focus.IsInsideTree() || focus.IsQueuedForDeletion() || !focus.IsVisibleInTree()
            || !scroll.IsAncestorOf(focus)) return;
        scroll.EnsureControlVisible(focus);
    }
}
