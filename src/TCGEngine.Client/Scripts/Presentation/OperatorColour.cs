// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The colour of a server operator's name, fixed and not part of any look: a name must not change colour with the
/// edition's palette, or players could not learn to read it. Godot-free so a test can state the contrast.
/// </summary>
public static class OperatorColour
{
    /// <summary>True gold, #FFC84A.</summary>
    public const byte Red = 0xFF, Green = 0xC8, Blue = 0x4A;

    /// <summary>Whether a role from the server is the operator's.</summary>
    public static bool IsOperator(string? role) => string.Equals(role, TCGEngine.Server.ChatRoles.Operator, StringComparison.Ordinal);

    /// <summary>WCAG contrast ratio of the gold on a background (opaque sRGB bytes).</summary>
    public static double ContrastOn(byte red, byte green, byte blue)
    {
        static double Lum(byte r, byte g, byte b)
        {
            static double Lin(byte c) { var s = c / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
            return 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(b);
        }
        var a = Lum(Red, Green, Blue); var b2 = Lum(red, green, blue);
        return (Math.Max(a, b2) + 0.05) / (Math.Min(a, b2) + 0.05);
    }

    /// <summary>The badge in front of a name, built here from the role and the badge word: a name or a message cannot carry it.</summary>
    public static string Marked(string name, string badge) => $"{badge} · {name}";
}
