// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Server;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Shared frontend controls; no room rules, session IDs or private game state. Colours, frames, pictures and the title
/// face are those of the look that is shown (<see cref="UiLook"/>).
/// </summary>
public static class FrontendStyle
{
    internal static Color Night => UiLook.Colors.Night;
    /// <summary>The look's lead colour: brass at the shared tables, the game's own colour in its own look.</summary>
    internal static Color Brass => UiLook.Colors.Lead;
    internal static Color Sage => UiLook.Colors.Quiet;
    private static Color Grove => UiLook.Colors.Grove;
    private static Color Seam => UiLook.Colors.Seam;
    private static Color Recess => UiLook.Colors.Recess;
    private static Color Focus => UiLook.Colors.Focus;
    private static readonly Color Clear = new(0, 0, 0, 0);

    // Scoped to the entry, lobby, waiting room and workshop; the match theme is unchanged.
    internal static void AddBackdrop(Control screen)
    {
        var ground = new ColorRect { Color = Night, MouseFilter = Control.MouseFilterEnum.Ignore };
        screen.AddChild(ground);
        ground.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // The same place as the main menu, out of focus and dark enough to read on.
        var picture = Picture("menu-ground");
        ground.AddChild(picture);
        picture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var ornament = Decoration(ground);
        var (corner, rule) = (new Color(UiLook.Now.RuleMark), new Color(UiLook.Now.Rule));
        ornament.Draw += () =>
        {
            var size = ornament.Size;
            var y = size.Y - 16;
            var middle = size.X / 2;
            if (middle < 50 || y < 16) return;
            ornament.DrawLine(new Vector2(24, y), new Vector2(middle - 14, y), rule, 1, true);
            ornament.DrawLine(new Vector2(middle + 14, y), new Vector2(size.X - 24, y), rule, 1, true);
            Diamond(ornament, new Vector2(middle, y), 6, corner);
        };
    }

    /// <summary>A finished picture of the menus, filling its control; missing art leaves the plain ground.</summary>
    internal static TextureRect Picture(string name) => new() {
        Texture = MenuArt(name), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>A menu picture by name: the shown look's own when it has one, otherwise the shared one.</summary>
    internal static Texture2D? MenuArt(string name) => Art(PicturePath(name, UiLook.Now));

    /// <summary>A drawing of the edition: its name plate or icon.</summary>
    internal static Texture2D? EditionArt(string name) => UiLook.Edition is { } edition ? Art($"{edition.ArtFolder}{name}.svg") : null;

    private const string PictureFolder = "res://Assets/UI/Menu/", FrameFolder = "res://Assets/UI/Frame/";

    private static string PicturePath(string name, UiPalette look)
    {
        var own = $"{PictureFolder}{look.Pictures}{name}.png";
        return look.Pictures.Length > 0 && ResourceLoader.Exists(own) ? own : $"{PictureFolder}{name}.png";
    }

    /// <summary>The other look's drawing of the same frame, or null for a texture that is no frame.</summary>
    internal static Texture2D? SameFrame(Texture2D texture, UiPalette from, UiPalette to)
    {
        var folder = FrameFolder + from.Frames;
        return texture.ResourcePath.StartsWith(folder, StringComparison.Ordinal) ? Art(FrameFolder + to.Frames + texture.ResourcePath[folder.Length..]) : null;
    }

    /// <summary>The other look's picture of the same name, or null for a texture that is no menu picture or stays.</summary>
    internal static Texture2D? SamePicture(Texture2D texture, UiPalette from, UiPalette to)
    {
        if (!texture.ResourcePath.StartsWith(PictureFolder, StringComparison.Ordinal)) return null;
        var name = texture.ResourcePath[PictureFolder.Length..^".png".Length];
        if (from.Pictures.Length > 0 && name.StartsWith(from.Pictures, StringComparison.Ordinal) && ResourceLoader.Exists($"{PictureFolder}{name[from.Pictures.Length..]}.png"))
            name = name[from.Pictures.Length..];
        var path = PicturePath(name, to);
        return path == texture.ResourcePath ? null : Art(path);
    }

    private static readonly Dictionary<string, Texture2D> Shared = [];

    // Shared by every menu screen and owned by this cache: no screen may dispose a picture another one still shows.
    private static Texture2D? Art(string path)
    {
        if (Shared.Remove(path, out var texture) && GodotObject.IsInstanceValid(texture)) { Shared.Add(path, texture); return texture; }
        texture = GD.Load<Texture2D>(path);
        if (texture is null) { GD.PushWarning("Missing local menu artwork: " + path); return null; }
        Shared.Add(path, texture);
        return texture;
    }

    /// <summary>One of the drawn frames of <c>Assets/UI/Frame</c>; <paramref name="border"/> is its fixed edge.</summary>
    private static StyleBoxTexture Frame(string name, int border, int margin, int shadow = 0)
    {
        var box = new StyleBoxTexture { Texture = Art($"{FrameFolder}{UiLook.Now.Frames}{name}.svg") };
        box.SetTextureMarginAll(border);
        box.SetContentMarginAll(margin);
        box.SetExpandMarginAll(shadow);
        return box;
    }

    internal static void AddFrame(Control control, string state, string name, int margin)
    {
        using var style = Frame(name, 14, margin);
        style.ContentMarginTop = style.ContentMarginBottom = Math.Min(margin, 9);
        control.AddThemeStyleboxOverride(state, style);
    }

    /// <summary>The rim laid over a picture; it cuts the picture's corners off.</summary>
    internal static NinePatchRect PictureRim(string name) => new() {
        Texture = Art($"{FrameFolder}{UiLook.Now.Frames}{name}.svg"), DrawCenter = false, MouseFilter = Control.MouseFilterEnum.Ignore,
        PatchMarginLeft = 26, PatchMarginRight = 26, PatchMarginTop = 26, PatchMarginBottom = 26,
    };

    /// <summary>A strip of picture with words on its quiet left side: the head of a screen, a room, a seat.</summary>
    /// <returns>The strip and the column to fill.</returns>
    internal static (PanelContainer Strip, VBoxContainer Copy, TextureRect Picture) Banner(string picture, int margin = 20, int gap = 4)
    {
        var strip = new PanelContainer { ClipContents = true };
        using (var plain = new StyleBoxEmpty()) strip.AddThemeStyleboxOverride("panel", plain);
        var art = Picture(picture); strip.AddChild(art);
        strip.AddChild(Wash([new Color(UiLook.Now.BannerShade + "f2"), new Color(UiLook.Now.BannerShade + "c4"), new Color(UiLook.Now.BannerShade + "22")], [0f, .45f, 1f], Vector2.Zero, Vector2.Right));
        var inner = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var side in new[] { "margin_left", "margin_right" }) inner.AddThemeConstantOverride(side, margin + 4);
        foreach (var side in new[] { "margin_top", "margin_bottom" }) inner.AddThemeConstantOverride(side, margin - 6);
        strip.AddChild(inner);
        var copy = Column(gap); copy.Alignment = BoxContainer.AlignmentMode.Center; copy.MouseFilter = Control.MouseFilterEnum.Ignore;
        inner.AddChild(copy);
        strip.AddChild(PictureRim("picture"));
        return (strip, copy, art);
    }

    /// <summary>The picture a game is shown with in the menus.</summary>
    internal static string GamePicture(string? gameId, string? format) => MatchPresentationProfile.For(gameId, format ?? "").Id switch
    {
        "vcard" => "vcard/tile-quick",
        _ => "tile-decks",
    };

    internal static TextureRect Wash(Color[] colors, float[] offsets, Vector2 from, Vector2 to, bool radial = false)
    {
        using var gradient = new Gradient { Colors = colors, Offsets = offsets };
        using var texture = new GradientTexture2D {
            Gradient = gradient, Width = radial ? 512 : 4, Height = radial ? 320 : 256,
            Fill = radial ? GradientTexture2D.FillEnum.Radial : GradientTexture2D.FillEnum.Linear,
            FillFrom = from, FillTo = to,
        };
        return new TextureRect {
            Texture = texture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    // Decoration is not a layout item and never intercepts scrolling, pointer or keyboard input.
    private static Control Decoration(Control parent)
    {
        var layer = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(layer, false, Node.InternalMode.Front);
        layer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.Resized += layer.QueueRedraw;
        return layer;
    }

    internal static void AddEngraving(Control parent, bool frame = false)
    {
        var layer = Decoration(parent);
        var engraving = UiLook.Now.Engraving;
        layer.Draw += () =>
        {
            var size = layer.Size;
            var edge = new Color(engraving + (frame ? "80" : "36"));
            if (size.X < 72 || size.Y < 40) return;
            if (frame)
            {
                foreach (var x in new[] { 18f, size.X - 18 })
                foreach (var y in new[] { 18f, size.Y - 18 })
                {
                    var inward = new Vector2(x < size.X / 2 ? 1 : -1, y < size.Y / 2 ? 1 : -1);
                    var origin = new Vector2(x, y);
                    layer.DrawLine(origin + new Vector2(6 * inward.X, 0), origin + new Vector2(39 * inward.X, 0), edge, 1, true);
                    layer.DrawLine(origin + new Vector2(0, 6 * inward.Y), origin + new Vector2(0, 39 * inward.Y), edge, 1, true);
                    Diamond(layer, origin, 4, edge);
                }
                return;
            }
            var center = new Vector2(size.X - 43, size.Y / 2);
            layer.DrawLine(new Vector2(size.X - 69, center.Y), new Vector2(size.X - 17, center.Y), edge, 1, true);
            Diamond(layer, center, 19, edge);
            Diamond(layer, center, 10, edge);
        };
    }

    private static void Diamond(Control layer, Vector2 center, float radius, Color color)
        => layer.DrawPolyline([center + Vector2.Up * radius, center + Vector2.Right * radius,
            center + Vector2.Down * radius, center + Vector2.Left * radius, center + Vector2.Up * radius], color, 1, true);

    internal static Label Heading(string text, int size, bool wrap = false)
    {
        var title = Text(text, size, MatchStyle.Text, wrap);
        Inscribe(title);
        return title;
    }

    /// <summary>The menus' title face. Letters it lacks (Japanese, Chinese) come from the ordinary font.</summary>
    internal static void Inscribe(Control control, int weight = 600, int spacing = 0)
    {
        var ordinary = control.GetThemeDefaultFont();
        if (GD.Load<Font>(UiLook.Now.TitleFont) is not { } inscription) return;
        using var face = new FontVariation { BaseFont = inscription, SpacingGlyph = spacing,
            VariationOpentype = new Godot.Collections.Dictionary { [TextServerManager.GetPrimaryInterface().NameToTag("wght")] = weight }, Fallbacks = [ordinary] };
        control.AddThemeFontOverride("font", face);
    }

    internal static PanelContainer Surface(int margin, bool featured = false)
    {
        var panel = new PanelContainer();
        Skin(panel, margin, featured);
        return panel;
    }

    internal static void Skin(Control panel, int margin, bool featured = false, bool inset = false)
    {
        if (inset)
        {
            MatchStyle.AddBox(panel, "panel", Recess, Seam, margin);
            return;
        }
        using var style = Frame(featured ? "panel-featured" : "panel", 36, margin, shadow: 8);
        panel.AddThemeStyleboxOverride("panel", style);
    }

    internal static Button Action(string text, bool primary = false)
    {
        var button = new Button {
            Text = text, CustomMinimumSize = new Vector2(0, 42), MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        button.AddThemeFontSizeOverride("font_size", 17);
        StyleAction(button, primary);
        return button;
    }

    internal static void StyleAction(Button button, bool primary = false)
    {
        AddFrame(button, "normal", primary ? "primary" : "action", 14);
        AddFrame(button, "hover", primary ? "primary-hover" : "action-hover", 14);
        AddFrame(button, "pressed", primary ? "primary-pressed" : "action-pressed", 14);
        AddFrame(button, "hover_pressed", primary ? "primary-pressed" : "action-pressed", 14);
        AddFrame(button, "focus", "focus", 0);
        AddFrame(button, "disabled", "action-disabled", 14);
        var text = primary ? Night : MatchStyle.Text;
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            button.AddThemeColorOverride(state, text);
        button.AddThemeColorOverride("font_disabled_color", new Color(UiLook.Now.DisabledText));
    }

    /// <summary>A button that leaves or gives something up: red in every look.</summary>
    internal static void StyleDanger(Button button)
    {
        StyleAction(button);
        AddFrame(button, "normal", "danger", 14);
        AddFrame(button, "hover", "danger-hover", 14);
        AddFrame(button, "pressed", "danger-pressed", 14);
        AddFrame(button, "hover_pressed", "danger-pressed", 14);
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            button.AddThemeColorOverride(state, Colors.White);
    }

    /// <summary>A small brass caption that names a group of controls, with a rule running to the edge.</summary>
    internal static Control Section(string text)
    {
        var row = Row(10);
        row.MouseFilter = Control.MouseFilterEnum.Ignore;
        row.AddChild(Text(text, 13, Brass));
        var rule = new HSeparator { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        using var line = new StyleBoxLine { Color = new Color(Brass, .3f), Thickness = 1 };
        rule.AddThemeStyleboxOverride("separator", line);
        row.AddChild(rule);
        return row;
    }

    /// <summary>
    /// A menu entry that leads somewhere else: a glyph above its caption. The caption stays the button's
    /// own text, so keyboard, screen reader and translation treat it like every other action.
    /// </summary>
    internal static Button Tile(string text, UiActionGlyph glyph, string help)
    {
        var button = Action(text);
        button.CustomMinimumSize = new Vector2(0, 80);
        button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        button.AddThemeFontSizeOverride("font_size", 15);
        button.TooltipText = help;
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.IconAlignment = HorizontalAlignment.Center;
        button.VerticalIconAlignment = VerticalAlignment.Top;
        UiActionGlyphs.Apply(button, glyph, 30);
        button.AddThemeConstantOverride("h_separation", 8);
        // The glyph is the part that should catch the eye; the caption keeps the ordinary text colour.
        foreach (var state in new[] { "icon_normal_color", "icon_focus_color" }) button.AddThemeColorOverride(state, Brass);
        foreach (var state in new[] { "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color" })
            button.AddThemeColorOverride(state, new Color(UiLook.Now.LeadBright));
        return button;
    }

    /// <summary>
    /// A modal window of the menus: no system frame, one featured surface. It stays a real window, so it
    /// keeps its own focus and blocks the screen it was opened from.
    /// </summary>
    /// <returns>The window, not yet in the tree, and the column to fill.</returns>
    internal static (Window Window, VBoxContainer Body) Dialog(string name, string title, Vector2I minimum, int gap = 14)
    {
        var window = new Window { Name = name, Title = title, Visible = false, Transient = true, Exclusive = true,
            Borderless = true, Unresizable = true, Transparent = true, TransparentBg = true, MinSize = minimum,
            Theme = UiLook.ControlTheme };
        var panel = Surface(28, featured: true); window.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // Deferred: the panel takes the window's size only after the window has opened.
        window.VisibilityChanged += () => { if (window.Visible) Callable.From(() => { if (GodotObject.IsInstanceValid(panel)) UiMotion.Reveal(panel); }).CallDeferred(); };
        var body = Column(gap); panel.AddChild(body);
        return (window, body);
    }

    // Only the form scrolls. Wrapped translations must not push confirmation out of the window.
    internal static (Window Window, VBoxContainer Body, HBoxContainer Actions) SetupDialog(
        string name, string title, string heading, int headingSize)
    {
        var (window, frame) = Dialog(name, title, new Vector2I(560, 360), 12);
        frame.AddChild(Heading(heading, headingSize, true));
        var scroll = Scroll("SetupScroll");
        frame.AddChild(scroll);
        var body = Column(12);
        body.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        // The scroll bar gets its own strip; without it, it lay on the right edge of the pictures and fields.
        var strip = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        strip.AddThemeConstantOverride("margin_right", 14); strip.AddChild(body);
        scroll.AddChild(strip);
        var actions = Row(8);
        frame.AddChild(actions);
        return (window, body, actions);
    }

    /// <summary>Dims a screen for exactly as long as the window above it exists.</summary>
    internal static void Dim(Control behind, Window window)
    {
        var veil = new ColorRect { Name = window.Name + "Veil", Color = new Color(UiLook.Now.Veil + "b8"), MouseFilter = Control.MouseFilterEnum.Stop };
        behind.AddChild(veil); veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // A window that fails while it is being filled never shows; its veil then has nothing to lie behind and must not lock the screen.
        veil.Visible = window.Visible;
        window.VisibilityChanged += () => { if (GodotObject.IsInstanceValid(veil)) veil.Visible = window.Visible; };
        // However the window goes away, the veil must not outlive it and lock the screen underneath.
        window.TreeExiting += () => { if (GodotObject.IsInstanceValid(veil) && !veil.IsQueuedForDeletion()) veil.QueueFree(); };
    }

    /// <summary>
    /// The opened list of a drop-down in the edition's frame, colours and font: panel, hover row, marks, separators. Rows get
    /// the height of a finger on a phone.
    /// </summary>
    internal static void StyleChoicePopup(PopupMenu popup)
    {
        var mobile = DeviceUi.IsMobile;
        var panel = new StyleBoxFlat { BgColor = Recess, BorderColor = Brass };
        panel.SetBorderWidthAll(2); panel.SetCornerRadiusAll(10); panel.SetContentMarginAll(6);
        var hover = new StyleBoxFlat { BgColor = new Color(UiLook.Now.FieldHover), BorderColor = Focus };
        hover.SetBorderWidthAll(1); hover.SetCornerRadiusAll(8);
        var line = new StyleBoxLine { Color = new Color(Seam, .8f), Thickness = 1 };
        popup.AddThemeStyleboxOverride("panel", panel);
        popup.AddThemeStyleboxOverride("hover", hover);
        popup.AddThemeStyleboxOverride("separator", line);
        popup.AddThemeStyleboxOverride("labeled_separator_left", line);
        popup.AddThemeStyleboxOverride("labeled_separator_right", line);
        foreach (var name in new[] { "font_color", "font_accelerator_color" }) popup.AddThemeColorOverride(name, MatchStyle.Text);
        popup.AddThemeColorOverride("font_hover_color", Colors.White);
        popup.AddThemeColorOverride("font_separator_color", Focus);
        popup.AddThemeColorOverride("font_disabled_color", new Color(UiLook.Now.QuietDisabledText));
        popup.AddThemeFontSizeOverride("font_size", mobile ? 21 : 16);
        popup.AddThemeConstantOverride("v_separation", mobile ? 26 : 10);
        popup.AddThemeConstantOverride("item_start_padding", mobile ? 18 : 10);
        popup.AddThemeConstantOverride("item_end_padding", mobile ? 18 : 10);
        popup.AddThemeConstantOverride("h_separation", 12);
        if (UiLook.ControlTheme is { } theme) popup.Theme = theme;
    }

    internal static void StyleField(Control field)
    {
        MatchStyle.AddBox(field, "normal", Recess, Seam, 10);
        MatchStyle.AddBox(field, "focus", Clear, Focus, 0);
        field.AddThemeColorOverride("font_color", MatchStyle.Text);
        if (field is OptionButton)
        {
            MatchStyle.AddBox(field, "hover", new Color(UiLook.Now.FieldHover), Brass, 10);
            MatchStyle.AddBox(field, "pressed", new Color(UiLook.Now.FieldHover), Focus, 10);
            MatchStyle.AddBox(field, "disabled", new Color(UiLook.Now.FieldDisabled), Seam, 10);
            foreach (var state in new[] { "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
                field.AddThemeColorOverride(state, MatchStyle.Text);
            field.AddThemeColorOverride("font_disabled_color", new Color(UiLook.Now.QuietDisabledText));
            StyleChoicePopup(((OptionButton)field).GetPopup());
        }
        if (field is LineEdit)
        {
            MatchStyle.AddBox(field, "read_only", Recess, Seam, 10);
            field.AddThemeColorOverride("font_placeholder_color", Sage);
            field.AddThemeColorOverride("caret_color", Focus);
        }
    }

    internal static void StyleList(ItemList list)
    {
        MatchStyle.AddBox(list, "panel", Recess, Seam, 8);
        MatchStyle.AddBox(list, "focus", Clear, Focus, 0);
        MatchStyle.AddBox(list, "hovered", Grove, Seam, 0);
        MatchStyle.AddBox(list, "selected", new Color(UiLook.Now.Selected), Seam, 0);
        MatchStyle.AddBox(list, "selected_focus", new Color(UiLook.Now.SelectedLit), Brass, 0);
        list.AddThemeColorOverride("font_color", MatchStyle.Text);
        list.AddThemeColorOverride("font_selected_color", MatchStyle.Text);
        list.AddThemeConstantOverride("v_separation", 6);
    }

    /// <summary>A selectable entry that draws its own content: a catalogue tile or a deck row.</summary>
    internal static void StyleEntry(Button button)
    {
        MatchStyle.AddBox(button, "normal", Recess, new Color(Seam, .55f), 0);
        MatchStyle.AddBox(button, "hover", new Color(UiLook.Now.EntryHover), Seam, 0);
        MatchStyle.AddBox(button, "pressed", new Color(UiLook.Now.EntryOn), Brass, 0);
        MatchStyle.AddBox(button, "hover_pressed", new Color(UiLook.Now.EntryOnHover), Brass, 0);
        MatchStyle.AddBox(button, "focus", Clear, Focus, 0);
        MatchStyle.AddBox(button, "disabled", Recess, new Color(Seam, .35f), 0);
    }

    /// <summary>A small toggle that narrows a list. Several stand side by side; each is on or off.</summary>
    internal static Button Chip(string text)
    {
        var chip = new Button {
            Text = text, ToggleMode = true, CustomMinimumSize = new Vector2(0, 32),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        chip.AddThemeFontSizeOverride("font_size", 14);
        MatchStyle.AddBox(chip, "normal", Recess, Seam, 8);
        MatchStyle.AddBox(chip, "hover", new Color(UiLook.Now.ChipHover), Brass, 8);
        MatchStyle.AddBox(chip, "pressed", new Color(UiLook.Now.ChipOn), Brass, 8);
        MatchStyle.AddBox(chip, "hover_pressed", new Color(UiLook.Now.ChipOnHover), Brass, 8);
        MatchStyle.AddBox(chip, "focus", Clear, Focus, 0);
        MatchStyle.AddBox(chip, "disabled", new Color(UiLook.Now.FieldDisabled), Seam, 8);
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            chip.AddThemeColorOverride(state, MatchStyle.Text);
        chip.AddThemeColorOverride("font_disabled_color", new Color(UiLook.Now.DisabledText));
        return chip;
    }

    /// <summary>An action that is there but not what the screen is for: no fill until the pointer is on it.</summary>
    internal static void StyleQuiet(Button button)
    {
        MatchStyle.AddBox(button, "normal", Clear, new Color(Seam, .7f), 10);
        MatchStyle.AddBox(button, "hover", new Color(UiLook.Now.ChipHover), Brass, 10);
        MatchStyle.AddBox(button, "pressed", new Color(UiLook.Now.QuietPressed), Focus, 10);
        MatchStyle.AddBox(button, "hover_pressed", new Color(UiLook.Now.QuietPressed), Focus, 10);
        MatchStyle.AddBox(button, "focus", Clear, Focus, 0);
        MatchStyle.AddBox(button, "disabled", Clear, new Color(Seam, .35f), 10);
        button.AddThemeFontSizeOverride("font_size", 15);
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            button.AddThemeColorOverride(state, Sage);
        button.AddThemeColorOverride("font_disabled_color", new Color(UiLook.Now.QuietDisabledText));
    }

    /// <summary>
    /// A window that waits for the player lies above everything a screen draws itself, a lesson's veil and panel (200, 210)
    /// and the result (300) included; what such a window leaves behind while its work goes on lies above the lesson only.
    /// </summary>
    internal const int DialogLayer = 400, DockLayer = 250;

    /// <summary>A quiet control that stands on the menu's picture itself, not on a panel: its words need a ground of their own.</summary>
    internal static void OnPicture(Control control, bool framed = true)
    {
        MatchStyle.AddBox(control, "normal", new Color(Recess, .92f), framed ? Seam : Clear, 10);
        control.AddThemeColorOverride("font_color", UiLook.Colors.Text);
    }

    /// <summary>A small square button that takes one step: the + and − of a tile or a row.</summary>
    internal static void StyleStep(Button button)
    {
        MatchStyle.AddBox(button, "normal", new Color(UiLook.Now.ChipHover), Seam, 2);
        MatchStyle.AddBox(button, "hover", new Color(UiLook.Now.QuietPressed), Brass, 2);
        MatchStyle.AddBox(button, "pressed", new Color(UiLook.Now.StepPressed), Focus, 2);
        MatchStyle.AddBox(button, "hover_pressed", new Color(UiLook.Now.StepPressedHover), Focus, 2);
        MatchStyle.AddBox(button, "focus", Clear, Focus, 0);
        MatchStyle.AddBox(button, "disabled", new Color(UiLook.Now.StepDisabled), new Color(Seam, .4f), 2);
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            button.AddThemeColorOverride(state, MatchStyle.Text);
        button.AddThemeColorOverride("font_disabled_color", new Color(UiLook.Now.StepDisabledText));
    }

    /// <summary>The recessed frame a status or a counter sits in; <paramref name="border"/> carries its state.</summary>
    internal static void SkinPill(Control panel, Color border)
    {
        using var style = MatchStyle.Box(Recess, border, 10);
        style.BorderWidthLeft = 4;
        panel.AddThemeStyleboxOverride("panel", style);
    }

    public static Label Text(string text, int size = 17, Color? color = null, bool wrap = false)
    {
        var label = MatchStyle.Label(text,size,color);
        label.AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
        return label;
    }
    public static VBoxContainer Column(int gap = 12)
    {
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation",gap); return box;
    }
    public static HBoxContainer Row(int gap = 12)
    {
        var box = new HBoxContainer(); box.AddThemeConstantOverride("separation",gap); return box;
    }
    public static PanelContainer Panel(int margin = 24)
    {
        var panel = new PanelContainer(); MatchStyle.AddBox(panel,"panel",new Color(UiLook.Now.PlainPanel),new Color(UiLook.Now.PlainEdge),margin); return panel;
    }
    public static Control Field(string title,Control control)
    {
        var box = Column(6); box.AddChild(Text(title,14,MatchStyle.Muted)); box.AddChild(control); return box;
    }
    public static LineEdit Input(string name,string placeholder,bool secret = false)
    {
        var input = new LineEdit { Name=name,PlaceholderText=placeholder,Secret=secret,CustomMinimumSize=new Vector2(0,42),SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
        input.AddThemeFontSizeOverride("font_size",17);
        StyleField(input);
        return input;
    }
    /// <summary>The recessed row of a menu toggle; its pressed state is visible without reading the mark.</summary>
    internal static void StyleToggle(CheckBox toggle)
    {
        MatchStyle.AddBox(toggle,"normal",Recess,Seam,8);
        MatchStyle.AddBox(toggle,"hover",Grove,Brass,8);
        MatchStyle.AddBox(toggle,"pressed",new Color(UiLook.Now.Selected),Focus,8);
        MatchStyle.AddBox(toggle,"hover_pressed",new Color(UiLook.Now.ToggleOnHover),Focus,8);
        MatchStyle.AddBox(toggle,"focus",Clear,Focus,0);
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            toggle.AddThemeColorOverride(state, MatchStyle.Text);
    }
    // The caption names label and state in the reader's language (FrontendToggle); it used to be the raw key plus a
    // German "EIN"/"AUS" in every language.
    public static FrontendToggle Toggle(string name,string label)
    {
        var toggle=FrontendToggle.Create(name,label);
        toggle.AddThemeFontSizeOverride("font_size",15);
        MatchStyle.AddBox(toggle,"normal",Recess,Seam,8);
        MatchStyle.AddBox(toggle,"hover",Grove,Brass,8);
        MatchStyle.AddBox(toggle,"pressed",new Color(UiLook.Now.Selected),Focus,8);
        MatchStyle.AddBox(toggle,"focus",Clear,Focus,0);
        return toggle;
    }
    public static OptionButton Choice(string name)
    {
        var choice = new OptionButton { Name=name,CustomMinimumSize=new Vector2(0,42),SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,FitToLongestItem=false,TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis };
        choice.AddThemeFontSizeOverride("font_size",16);
        StyleField(choice);
        return choice;
    }
    /// <summary>
    /// A list that scrolls down. The bar's width is always reserved: with a bar that comes and goes, a list of wrapped rows at
    /// the edge of overflowing flips forever inside one engine flush (bar on, rows narrower and taller; bar off, wider and
    /// shorter) and the client freezes, then dies. Every ScrollContainer of the client keeps to this (ScrollBarWidthTests).
    /// </summary>
    public static ScrollContainer Scroll(string name)
        => TouchLists.Prepare(new ScrollContainer { Name=name,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,VerticalScrollMode=ScrollContainer.ScrollMode.Reserve,SizeFlagsVertical=Control.SizeFlags.ExpandFill });
    // The key comes from FormatLabels, which asks the game modules' published format sets instead of
    // a list typed here - the list was how master-duel, tcg and ocg ended up printing raw ids (ROADMAP M5al).
    // An id no module publishes stays literal on purpose: "future.game-v1" has no label to translate.
    public static string FormatName(string value) => FormatLabels.LabelKey(value) is { } key
        ? UiLocalization.Text(key)
        : value;
    public static string ArrangementName(string value) => value switch {
        LobbyFormat.Duel=>UiLocalization.Text("lobby.arrangement.duel"),
        LobbyFormat.FreeForAll=>UiLocalization.Text("lobby.arrangement.free_for_all"),
        LobbyFormat.TwoVersusTwo=>UiLocalization.Text("lobby.arrangement.two_versus_two"),
        _=>value
    };
    /// <summary>A room's shelf accent; the game id is asked first, because a format name alone can be any game's.</summary>
    public static Color Accent(string format, string? gameId = null) => MatchPresentationProfile.For(gameId, format).Id switch {
        "vcard"=>new Color("5fd6ff"),
        _=>MatchStyle.Mint
    };
}
