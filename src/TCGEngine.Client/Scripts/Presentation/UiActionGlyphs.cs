// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public enum UiActionGlyph
{
    Decks, Refresh, Save, Import, Upload, Close, Menu, Enter, Locked, Artwork,
    Attack, Block, Play, Ability, Stop, Set, Summon, Move, More, History, Chat, Target,
    Learn, Online, Host, Quit, Start, Back, Cast, Donate,
    Voice, VoiceOff, Repeat,
}

/// <summary>Bounded shared, project-original symbols. Captions remain the action's accessible meaning.</summary>
public static class UiActionGlyphs
{
    private static readonly Dictionary<UiActionGlyph, Texture2D> Textures = [];

    /// <summary>The shared texture of a glyph, or null when the local asset is missing.</summary>
    /// <remarks>
    /// Called by scene-thread control construction, never by catalogue readers or per-frame polling.
    /// The texture is shared and stays owned by this cache; callers must not dispose it.
    /// </remarks>
    public static Texture2D? Texture(UiActionGlyph glyph)
    {
        if (Textures.TryGetValue(glyph, out var texture)) return texture;
        var name = glyph switch {
            UiActionGlyph.Decks => "decks", UiActionGlyph.Refresh => "refresh", UiActionGlyph.Save => "save",
            UiActionGlyph.Import => "import", UiActionGlyph.Upload => "upload", UiActionGlyph.Close => "close",
            UiActionGlyph.Menu => "menu", UiActionGlyph.Enter => "enter", UiActionGlyph.Locked => "locked",
            UiActionGlyph.Artwork => "artwork",
            UiActionGlyph.Attack => "attack", UiActionGlyph.Block => "block", UiActionGlyph.Play => "play",
            UiActionGlyph.Ability => "ability", UiActionGlyph.Stop => "stop", UiActionGlyph.Set => "set",
            UiActionGlyph.Summon => "summon", UiActionGlyph.Move => "move", UiActionGlyph.More => "more",
            UiActionGlyph.History => "history", UiActionGlyph.Chat => "chat", UiActionGlyph.Target => "target",
            UiActionGlyph.Learn => "learn", UiActionGlyph.Online => "online", UiActionGlyph.Host => "host",
            UiActionGlyph.Quit => "quit", UiActionGlyph.Start => "start",
            UiActionGlyph.Back => "back", UiActionGlyph.Cast => "cast", UiActionGlyph.Donate => "donate",
            UiActionGlyph.Voice => "voice", UiActionGlyph.VoiceOff => "voice-off", UiActionGlyph.Repeat => "repeat",
            _ => throw new ArgumentOutOfRangeException(nameof(glyph)),
        };
        texture = GD.Load<Texture2D>($"res://Assets/UI/Actions/{name}.svg");
        if (texture is null)
        {
            GD.PushWarning("Missing local UI action glyph: " + name);
            return null; // The ordinary labeled action remains usable without decorative art.
        }
        Textures.Add(glyph, texture);
        return texture;
    }

    public static void Apply(Button button, UiActionGlyph glyph) => Apply(button, glyph, 20);

    /// <param name="size">Largest drawn edge in logical pixels; captions keep their own font size.</param>
    public static void Apply(Button button, UiActionGlyph glyph, int size)
    {
        if (Texture(glyph) is not { } texture) return;
        button.Icon = texture;
        // Expanded icons contribute no minimum width and disappear on shrink-wrapped footer buttons.
        button.ExpandIcon = false;
        button.AddThemeConstantOverride("icon_max_width", size);
        button.AddThemeConstantOverride("h_separation", 6);
        foreach (var (icon, text) in new[] {
            ("icon_normal_color", "font_color"), ("icon_hover_color", "font_hover_color"),
            ("icon_pressed_color", "font_pressed_color"), ("icon_hover_pressed_color", "font_hover_pressed_color"),
            ("icon_focus_color", "font_focus_color"), ("icon_disabled_color", "font_disabled_color"),
        }) button.AddThemeColorOverride(icon, button.GetThemeColor(text));
    }
}
