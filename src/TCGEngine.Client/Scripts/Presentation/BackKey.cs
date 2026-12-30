// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What the system's Back (Android's button or swipe) does: it presses the way out the player sees. Every screen names the button
/// that leaves it, so Back asks the same questions, saves the same things and says the same goodbye as that button.
/// </summary>
internal static class BackKey
{
    private const string Group = "back_key", Level = "back_key_level";

    /// <summary>Which way out is taken when several are visible: the one of what lies on top.</summary>
    internal const int Screen = 0, Workshop = 1, Dialog = 2, Viewer = 3;

    /// <summary>Names a button as the way out of its screen.</summary>
    internal static void Leaves(BaseButton button, int level = Screen) => Add(button, level);

    /// <summary>Names a menu whose pages go back one by one.</summary>
    internal static void Leaves(MatchMenu menu) => Add(menu, Dialog);

    private static void Add(Control way, int level) { way.SetMeta(Level, level); way.AddToGroup(Group); }

    /// <summary>One step back. False when nothing on the screen names a way out.</summary>
    internal static bool Step(SceneTree tree)
    {
        if (tree.Root.GetEmbeddedSubwindows().LastOrDefault(window => window.Visible) is { } window)
        {
            // The same two things a click on a window's own close button does.
            if (window is Popup) { window.Hide(); return true; }
            window.PropagateNotification((int)Node.NotificationWMCloseRequest);
            if (GodotObject.IsInstanceValid(window) && window.Visible) window.EmitSignal(Window.SignalName.CloseRequested);
            return true;
        }

        Control? top = null; var level = -1;
        foreach (var node in tree.GetNodesInGroup(Group))
            if (node is Control way && way.IsVisibleInTree() && !way.IsQueuedForDeletion() && way.GetMeta(Level).AsInt32() is var own && own >= level)
                (top, level) = (way, own);
        switch (top)
        {
            case MatchMenu menu: menu.StepBack(); return true;
            // A way out that is closed for the moment is still the way out: nothing else is taken instead.
            case BaseButton button: if (!button.Disabled) button.EmitSignal(BaseButton.SignalName.Pressed); return true;
            default: return false;
        }
    }
}
