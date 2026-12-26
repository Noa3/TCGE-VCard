// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>The small movements of menus and panels: one place for their length, and for switching them off.</summary>
/// <remarks>
/// A movement never carries meaning or holds anything up: the control is in its final place, focusable and clickable
/// from the first frame. Scripted visual checks compare still pictures, so they run without it unless they pass
/// <c>--motion</c>.
/// </remarks>
public static class UiMotion
{
    public const float Quick = .10f, Panel = .16f, Screen = .22f, Match = .42f;

    /// <summary>A scripted check that did not ask for movement.</summary>
    public static readonly bool Scripted = OS.GetCmdlineUserArgs() is var arguments
        && arguments.Contains("--visual-check") && !arguments.Contains("--motion");

    /// <summary>The player's own setting; <see cref="ClientPreferences.ApplyDevice"/> keeps it current.</summary>
    public static bool Reduced { get; set; }

    public static bool Enabled => !Reduced && !Scripted;

    /// <summary>Lets a control that was just shown arrive: it fades in and grows the last few percent.</summary>
    public static void Reveal(Control control, float seconds = Panel, float from = .97f)
    {
        if (!Enabled || !control.IsInsideTree()) return;
        Stop(control);
        control.PivotOffset = control.Size / 2;
        control.Scale = Vector2.One * from; control.Modulate = control.Modulate with { A = 0 };
        var tween = control.CreateTween().SetParallel();
        tween.TweenProperty(control, "scale", Vector2.One, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(control, "modulate:a", 1f, seconds * .7f);
        control.SetMeta(Running, tween);
    }

    /// <summary>Ends a movement where it was going, for a control that is hidden or measured in the middle of it.</summary>
    public static void Stop(Control control)
    {
        if (!control.HasMeta(Running)) return;
        if (control.GetMeta(Running).AsGodotObject() is Tween tween && GodotObject.IsInstanceValid(tween)) tween.Kill();
        control.RemoveMeta(Running);
        control.Scale = Vector2.One; control.Modulate = control.Modulate with { A = 1 };
    }

    private static readonly StringName Running = "ui_motion";
}
