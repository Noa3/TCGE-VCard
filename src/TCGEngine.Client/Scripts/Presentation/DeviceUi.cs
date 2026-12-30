// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Where the menus differ between a phone and a desktop window.</summary>
public static class DeviceUi
{
    /// <summary>True on a phone or tablet: no keyboard pages, no window, display or taskbar settings.</summary>
    public static bool IsMobile => DeviceUiRule.IsMobile(OS.HasFeature("mobile"), OS.GetCmdlineUserArgs());

    /// <summary>True where lists are rolled with a finger: a phone, and a computer with a touch screen.</summary>
    public static bool Touch => IsMobile || DisplayServer.IsTouchscreenAvailable();

    /// <summary>The diameter of a card's round symbols on this device (<see cref="DeviceUiRule.SymbolSize"/>).</summary>
    public static float SymbolSize(Viewport viewport, float desktop)
    {
        return !IsMobile ? desktop : DeviceUiRule.SymbolSize(true, desktop, Density, viewport.GetFinalTransform().Scale.X);
    }

    /// <summary>How much larger the menus are drawn on this device (<see cref="DeviceUiRule.MenuScale"/>).</summary>
    public static float MenuScale(Window window) => !IsMobile ? 1 : DeviceUiRule.MenuScale(true, Density, window.Size.X, window.Size.Y);

    /// <summary>How much a window over a match table grows to stand as large as in the menus, whose scale rests meanwhile.</summary>
    public static float OverTable(Window window) => !IsMobile ? 1 : MenuScale(window) / window.ContentScaleFactor;

    private static float Density
    {
        get
        {
            var set = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith(DeviceUiRule.DensitySwitch, StringComparison.Ordinal));
            return set is not null && int.TryParse(set[DeviceUiRule.DensitySwitch.Length..], out var asked) ? asked : DisplayServer.ScreenGetDpi();
        }
    }

    private static Window? _menus;
    private static int _tables;

    /// <summary>Draws the application's menus at this device's size from now on, also after a phone is folded or turned.</summary>
    public static void ScaleMenus(Window window)
    {
        if (!IsMobile) return;
        _menus = window;
        window.SizeChanged += Scale;
        Scale();
    }

    /// <summary>A match table came up or went: it is composed for the authored size, so the menus' scale rests meanwhile.</summary>
    public static void TableShown(bool shown)
    {
        _tables += shown ? 1 : -1;
        if (_menus is not null) Callable.From(Scale).CallDeferred();
    }

    /// <summary>Display pixels per unit of a control's canvas: its window's stretching, and that of the windows it lies in.</summary>
    internal static float DisplayScale(Node node)
    {
        var scale = 1f;
        for (var window = node.GetWindow(); window is not null;)
        {
            scale *= window.Size.Y / Math.Max(1f, window.GetVisibleRect().Size.Y);
            var around = window.IsEmbedded() ? window.GetParent()?.GetWindow() : null;
            window = around == window ? null : around;
        }
        return scale;
    }

    private static void Scale()
    {
        if (_menus is null || !GodotObject.IsInstanceValid(_menus)) return;
        var scale = _tables > 0 ? 1 : MenuScale(_menus);
        if (!Mathf.IsEqualApprox(_menus.ContentScaleFactor, scale)) _menus.ContentScaleFactor = scale;
    }
}
