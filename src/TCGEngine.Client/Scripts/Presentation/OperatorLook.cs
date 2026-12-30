// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>Draws the operator's mark on a label: gold, with the badge word in front, from the role only.</summary>
public static class OperatorLook
{
    public static Color Gold => new(OperatorColour.Red / 255f, OperatorColour.Green / 255f, OperatorColour.Blue / 255f);

    public static string Badge() => UiLocalization.Text("chat.badge.operator");

    /// <summary>Sets the label's text to the name, and for an operator to badge and name in gold.</summary>
    public static void Name(Label label, string name, bool isOperator)
    {
        label.Text = isOperator ? OperatorColour.Marked(name, Badge()) : name;
        if (isOperator) label.AddThemeColorOverride("font_color", Gold);
        else label.RemoveThemeColorOverride("font_color");
    }
}
