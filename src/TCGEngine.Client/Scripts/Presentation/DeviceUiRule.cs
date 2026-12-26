// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>The one rule that tells a phone-like device from a desktop window; Godot-free so a test can state it.</summary>
public static class DeviceUiRule
{
    /// <summary>The scripted switch that makes a desktop run show the phone's menus.</summary>
    public const string Switch = "--mobile-ui";

    /// <summary>A device with the engine's "mobile" feature, or any run that asks for it with <see cref="Switch"/>.</summary>
    public static bool IsMobile(bool hasMobileFeature, IEnumerable<string> userArguments) =>
        hasMobileFeature || userArguments.Contains(Switch, StringComparer.Ordinal);

    /// <summary>The scripted switch that gives a desktop run a phone's screen density, as <c>--mobile-dpi=400</c>.</summary>
    public const string DensitySwitch = "--mobile-dpi=";

    /// <summary>How high the menus' usual text (16 units) stands on glass, in millimetres: what a phone's own apps use.</summary>
    private const float TextMillimetres = 2.1f;

    // The smallest interface the menus and the deck workshop are laid out for, in the interface's own units.
    private const float LeastWidth = 1180, LeastHeight = 790;

    /// <summary>
    /// How much larger a phone draws the menus than the authored 1600 x 900 fitted into its screen: until their text is as
    /// large as other apps' text, but never so large that a page no longer has the room it needs. The table keeps its own size.
    /// </summary>
    public static float MenuScale(bool mobile, float dotsPerInch, float width, float height)
    {
        if (!mobile || dotsPerInch <= 0 || width <= 0 || height <= 0) return 1;
        var fitted = Math.Min(width / 1600, height / 900);
        var wanted = TextMillimetres / 25.4f * dotsPerInch / (16 * fitted);
        var room = Math.Min(width / fitted / LeastWidth, height / fitted / LeastHeight);
        return Math.Max(1, Math.Min(wanted, room));
    }

    /// <summary>How wide a round symbol is on glass, in millimetres: a thumb's width, so it is hit without aiming.</summary>
    private const float SymbolMillimetres = 10.5f;

    /// <summary>
    /// The diameter of a card's round symbols in the interface's own units: the desktop size, and on a phone as large as a
    /// thumb needs, whatever the screen's density and the interface's scale are.
    /// </summary>
    public static float SymbolSize(bool mobile, float desktop, float dotsPerInch, float pixelsPerUnit) =>
        !mobile || dotsPerInch <= 0 || pixelsPerUnit <= 0 ? desktop
            : Math.Clamp(SymbolMillimetres / 25.4f * dotsPerInch / pixelsPerUnit, Math.Max(desktop, 88), 132);
}
