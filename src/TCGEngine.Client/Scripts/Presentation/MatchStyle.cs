// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>The match's controls. The colours are the roles of the look that is shown (<see cref="UiLook"/>).</summary>
public static class MatchStyle
{
    public static Color Ink => UiLook.Colors.Ink;
    public static Color Panel => UiLook.Colors.Panel;
    public static Color Gold => UiLook.Colors.Gold;
    public static Color Text => UiLook.Colors.Text;
    public static Color Muted => UiLook.Colors.Muted;
    public static Color Mint => UiLook.Colors.Mint;
    public static Color Danger => UiLook.Colors.Danger;
    /// <summary>The edge of a control that is held, on, or has the keyboard.</summary>
    public static Color Press => UiLook.Colors.Press;

    public static StyleBoxFlat Box(Color color, Color? border = null, int margin = 12) => new()
    {
        BgColor = color, BorderColor = border ?? UiLook.Colors.Edge,
        BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
        CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
        ContentMarginLeft = margin, ContentMarginRight = margin, ContentMarginTop = margin, ContentMarginBottom = margin,
    };

    public static Label Label(string text, int size = 18, Color? color = null)
    {
        using var theme = LabelTheme(size, color ?? Text);
        return new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, Theme = theme };
    }

    private static Theme LabelTheme(int size, Color color)
    {
        var theme = new Theme();
        theme.SetFontSize("font_size", "Label", size);
        theme.SetColor("font_color", "Label", color);
        return theme;
    }

    public static Button Button(string text, bool primary = false)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(0, 42), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        button.AddThemeFontSizeOverride("font_size", 17);
        button.AddThemeColorOverride("font_color", primary ? Ink : Text);
        button.AddThemeColorOverride("font_hover_color", primary ? Ink : Text);
        button.AddThemeColorOverride("font_pressed_color", primary ? Ink : Text);
        button.AddThemeColorOverride("font_hover_pressed_color", primary ? Ink : Text);
        button.AddThemeColorOverride("font_focus_color", primary ? Ink : Text);
        button.AddThemeColorOverride("font_disabled_color", Muted);
        AddBox(button, "normal", primary ? Gold : Panel, primary ? Gold : null, 10);
        AddBox(button, "hover", primary ? Gold.Lightened(.18f) : new Color(UiLook.Now.ButtonHover), Gold, 10);
        var pressed = primary ? Gold.Darkened(.08f) : new Color(UiLook.Now.ButtonPressed);
        AddBox(button, "pressed", pressed, primary ? Gold : Press, 10);
        AddBox(button, "hover_pressed", pressed, primary ? Gold : Press, 10);
        using var ring = Box(Colors.Transparent, Press, 0);
        ring.DrawCenter = false;
        ring.BorderWidthLeft = ring.BorderWidthRight = ring.BorderWidthTop = ring.BorderWidthBottom = 2;
        button.AddThemeStyleboxOverride("focus", ring);
        AddBox(button, "disabled", new Color(UiLook.Now.ButtonDisabled), null, 10);
        return button;
    }

    internal static void AddBox(Control control, string state, Color color, Color? border, int margin)
    {
        // The native control keeps its own reference; release only the factory's temporary wrapper.
        using var style = Box(color, border, margin);
        style.BorderWidthBottom = Line(state, UiLook.Now);
        control.AddThemeStyleboxOverride(state, style);
    }

    /// <summary>The line under a control's box in a state: thicker under the pointer and while held or on, so that colour is not the only sign.</summary>
    internal static int Line(string state, UiPalette look) => state switch
    {
        "hover" or "hovered" => look.HoverLine,
        "pressed" or "hover_pressed" or "selected" or "selected_focus" => look.PressedLine,
        _ => 1,
    };

    /// <summary>
    /// A floating card: the opaque, rounded, softly shadowed backing of a prompt that sits on the table.
    /// </summary>
    /// <remarks>Unlike <see cref="Box"/> it is meant to be read on top of a busy 3D scene.</remarks>
    internal static void AddCard(Control control, Color border, int margin = 16, int radius = 14)
    {
        using var style = Box(new Color(UiLook.Now.Plate + "f2"), border, margin);
        style.CornerRadiusBottomLeft = style.CornerRadiusBottomRight = style.CornerRadiusTopLeft = style.CornerRadiusTopRight = radius;
        style.ShadowColor = new Color(0, 0, 0, .45f); style.ShadowSize = 14; style.ShadowOffset = new Vector2(0, 4);
        control.AddThemeStyleboxOverride("panel", style);
    }

    /// <summary>
    /// A round utility button that shows only a glyph. Its caption stays the tooltip and the accessible name.
    /// </summary>
    /// <param name="captionKey">A localization key; Godot translates it like every other caption here.</param>
    public static Button RoundIcon(UiActionGlyph glyph, string captionKey, int size = 46)
    {
        var button = new Button
        {
            CustomMinimumSize = new Vector2(size, size), TooltipText = captionKey, AccessibilityName = captionKey,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand, FocusMode = Control.FocusModeEnum.All,
            Icon = UiActionGlyphs.Texture(glyph), ExpandIcon = true, IconAlignment = HorizontalAlignment.Center,
            VerticalIconAlignment = VerticalAlignment.Center,
        };
        // Without its glyph the button would be an unlabeled disc; fall back to the caption instead.
        if (button.Icon is null) { button.Text = captionKey; button.ExpandIcon = false; }
        // Reachable by keyboard, but a pointer click must not leave the keyboard here: Space belongs to the
        // table's main button, and a clicked corner button would otherwise answer it by toggling again.
        button.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left }
                && GodotObject.IsInstanceValid(button) && button.IsInsideTree() && button.HasFocus())
                button.CallDeferred(Control.MethodName.ReleaseFocus);
        };
        AddDisc(button, "normal", new Color(UiLook.Now.Plate + "e6"), new Color(UiLook.Now.DiscEdge), size);
        AddDisc(button, "hover", new Color(UiLook.Now.DiscHover), Gold, size);
        AddDisc(button, "pressed", new Color(UiLook.Now.ButtonPressed), Press, size);
        AddDisc(button, "hover_pressed", new Color(UiLook.Now.ButtonPressed), Press, size);
        AddDisc(button, "disabled", new Color(UiLook.Now.Plate + "a0"), new Color(UiLook.Now.DiscDisabledEdge), size);
        using (var ring = Disc(Colors.Transparent, Press, size))
        {
            ring.DrawCenter = false;
            ring.BorderWidthLeft = ring.BorderWidthRight = ring.BorderWidthTop = ring.BorderWidthBottom = 2;
            ring.ExpandMarginLeft = ring.ExpandMarginRight = ring.ExpandMarginTop = ring.ExpandMarginBottom = 3;
            button.AddThemeStyleboxOverride("focus", ring);
        }
        foreach (var state in new[] { "icon_normal_color", "icon_focus_color" }) button.AddThemeColorOverride(state, Text);
        foreach (var state in new[] { "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color" })
            button.AddThemeColorOverride(state, Colors.White);
        button.AddThemeColorOverride("icon_disabled_color", Muted.Darkened(.35f));
        button.AddThemeFontSizeOverride("font_size", 14);
        return button;
    }

    private static StyleBoxFlat Disc(Color fill, Color border, int size)
    {
        var inset = Math.Max(8, size / 4);
        return new StyleBoxFlat
        {
            BgColor = fill, BorderColor = border, CornerDetail = 12,
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            CornerRadiusTopLeft = size, CornerRadiusTopRight = size, CornerRadiusBottomLeft = size, CornerRadiusBottomRight = size,
            ContentMarginLeft = inset, ContentMarginRight = inset, ContentMarginTop = inset, ContentMarginBottom = inset,
            ShadowColor = new Color(0, 0, 0, .4f), ShadowSize = 5, ShadowOffset = new Vector2(0, 2),
        };
    }

    private static void AddDisc(Button button, string state, Color fill, Color border, int size)
    {
        using var style = Disc(fill, border, size);
        button.AddThemeStyleboxOverride(state, style);
    }
}
