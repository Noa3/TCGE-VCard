// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Which <see cref="UiPalette"/> the controls being built take their colours, frames, menu pictures and title face from.
/// </summary>
/// <remarks>
/// <para>
/// <b>One place, asked while a control is built.</b> <see cref="FrontendStyle"/> and <see cref="MatchStyle"/> read
/// <see cref="Now"/>; no screen picks colours of its own. The screen that is shown sets the look
/// (<see cref="Show"/>); a dialog or the workshop above it sets one for as long as it is open (<see cref="Over"/>).
/// </para>
/// <para>
/// <b>The edition.</b> <see cref="Edition"/> puts the whole application into its edition's look, whatever a screen asks
/// for. Set it before the first control is built. A check of the full client has a switch that does the same.
/// </para>
/// </remarks>
public static partial class UiLook
{
    private sealed record Layer(Node? Owner, UiPalette Look, bool OfScreen);

    private static UiPalette _screen = UiPalette.Arena;
    private static readonly List<Layer> Above = [];
    private static LookColors _colors = new(UiPalette.Arena);

    /// <summary>
    /// The look the whole application wears when it is one game's edition (<see cref="EditionLook"/>), set by that
    /// edition's <c>ClientEdition</c> before the first screen is built; null: the shared look, each screen asks per game.
    /// </summary>
    public static EditionLook? Edition { get; set; } = EditionLookFromCommandLine();

    /// <summary>The look of what is being built now.</summary>
    public static UiPalette Now => Edition is { } edition ? edition.Palette : Above.Count > 0 ? Above[^1].Look : _screen;

    /// <summary>An edition look a check asks for on the command line (<c>--&lt;id&gt;-look</c>); none in a player's start.</summary>
    private static EditionLook? EditionLookFromCommandLine()
    {
        var arguments = OS.GetCmdlineUserArgs();
        return EditionLook.Known.FirstOrDefault(look => arguments.Contains("--" + look.Id + "-look"));
    }

    /// <summary>The colours most controls ask for, parsed once per look.</summary>
    internal static LookColors Colors
    {
        get
        {
            var now = Now;
            if (!ReferenceEquals(_colors.Look, now)) _colors = new LookColors(now);
            return _colors;
        }
    }

    /// <summary>The look's theme for what Godot draws itself, or null for the project's own.</summary>
    internal static Theme? ControlTheme => Now.ControlTheme.Length > 0 ? GD.Load<Theme>(Now.ControlTheme) : null;

    /// <summary>The look of a game's own screens.</summary>
    public static UiPalette Of(string? gameId, string? format = null)
    {
        var table = MatchPresentationProfile.For(gameId, format);
        if (table == MatchPresentationProfile.VCard) return UiPalette.VCard;
        return UiPalette.Arena;
    }

    /// <summary>The look of the screen that is about to be built; what the screen before it had asked for is over.</summary>
    public static void Show(UiPalette look)
    {
        _screen = look;
        Above.RemoveAll(layer => layer.OfScreen);
    }

    /// <summary>
    /// The look of something above the screen until it leaves the tree: a dialog, the workshop. A second call for the same
    /// owner changes it. <paramref name="ofScreen"/> marks a part of the screen itself, which ends with the next <see cref="Show"/>.
    /// </summary>
    internal static void Over(Node owner, UiPalette look, bool ofScreen = false)
    {
        var known = Above.FindIndex(layer => ReferenceEquals(layer.Owner, owner));
        if (known >= 0) { Above[known] = Above[known] with { Look = look }; return; }
        Above.Add(new Layer(owner, look, ofScreen));
        owner.TreeExited += () => Above.RemoveAll(layer => ReferenceEquals(layer.Owner, owner));
    }

    /// <summary>The look of what is built until the scope is disposed.</summary>
    internal static Scope Within(UiPalette look)
    {
        var layer = new Layer(null, look, false);
        Above.Add(layer);
        return new Scope(() => Above.RemoveAll(other => ReferenceEquals(other, layer)));
    }

    internal readonly struct Scope(Action end) : IDisposable { public void Dispose() => end(); }

    /// <summary>
    /// Puts a finished part into another look for as long as it stays: a workshop whose game changes, a match screen that
    /// learns its game after it was built.
    /// </summary>
    /// <returns>The look it has now, to be handed in as <paramref name="built"/> the next time.</returns>
    internal static UiPalette Change(Control part, UiPalette built, UiPalette look, bool ofScreen = false)
    {
        Over(part, look, ofScreen);
        var now = Now;
        if (!ReferenceEquals(built, now)) new Repaint(built, now).Visit(part);
        if (now.ControlTheme.Length > 0 || !ReferenceEquals(built, now)) GiveTheme(part);
        return now;
    }

    /// <summary>Gives the nodes of a scene file, which are written in the shared look, the colours of the shown one.</summary>
    internal static void DressScene(Control scene)
    {
        if (ReferenceEquals(Now, UiPalette.Arena)) return;
        scene.Theme = ControlTheme;
        new Repaint(UiPalette.Arena, Now).Visit(scene);
    }

    /// <summary>The veil behind a match's menu: the shared one has ink and line work of its own.</summary>
    internal static void DressVeil(ColorRect veil)
    {
        if (Now.ModalVeil.Length == 0 || veil.Material is not ShaderMaterial ink) return;
        var dark = new Color(Now.ModalVeil);
        ink.SetShaderParameter("ink_centre", new Vector3(dark.R, dark.G, dark.B));
        ink.SetShaderParameter("ink_rim", new Vector3(dark.R, dark.G, dark.B) * 1.7f);
        ink.SetShaderParameter("line_strength", 0f);
    }

    // A theme reaches a control through its parents, and a canvas layer in between ends that: every layer starts anew.
    private static void GiveTheme(Control part)
    {
        var theme = ControlTheme;
        part.Theme = theme;
        foreach (var layer in part.FindChildren("*", nameof(CanvasLayer), true, false))
            foreach (var child in layer.GetChildren().OfType<Control>()) child.Theme = theme;
    }

    // ------------------------------------------------------------------ changing a finished screen

    private static readonly string[] BoxNames = ["panel", "normal", "hover", "pressed", "hover_pressed", "focus", "disabled",
        "read_only", "hovered", "selected", "selected_focus", "background", "fill", "separator"];
    private static readonly string[] ColorNames = ["font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color",
        "font_focus_color", "font_disabled_color", "font_placeholder_color", "font_selected_color", "font_outline_color", "caret_color",
        "icon_normal_color", "icon_focus_color", "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color", "icon_disabled_color"];
    private static readonly HashSet<string> HeldBoxes = ["pressed", "hover_pressed", "focus"];

    /// <summary>
    /// Changes finished controls from one look to the other in place: every control keeps its node, its text, its focus and
    /// what was typed. A colour is recognised by its value, so a colour that is no role's (an element, a rarity) stays.
    /// </summary>
    private sealed class Repaint
    {
        private readonly UiPalette _from, _to;
        private readonly Dictionary<string, Color> _map = [];
        private readonly HashSet<ulong> _done = [];
        private readonly Color _heldFrom, _heldTo;

        public Repaint(UiPalette from, UiPalette to)
        {
            _from = from; _to = to;
            _heldFrom = new Color(from.Press); _heldTo = new Color(to.Press);
            var targets = to.Roles();
            foreach (var ((_, value), index) in from.Roles().Select((role, index) => (role, index)))
            {
                var (a, b) = (new Color(value), new Color(targets[index].Value));
                _map.TryAdd(a.ToHtml(), b);
                // The shades the style classes derive from a role.
                foreach (var part in new[] { .08f, .18f, .2f, .22f, .25f, .3f, .35f, .4f, .45f, .5f, .55f, .65f }) _map.TryAdd(a.Darkened(part).ToHtml(), b.Darkened(part));
                _map.TryAdd(a.Lightened(.18f).ToHtml(), b.Lightened(.18f));
            }
        }

        private Color Of(Color color, bool held = false)
        {
            if (color.A <= 0) return color;
            if (held && color.IsEqualApprox(_heldFrom)) return _heldTo;
            if (_map.TryGetValue(color.ToHtml(), out var same)) return same;
            // A role with a strength of its own ("Seam at 55 %") keeps the strength.
            return _map.TryGetValue((color with { A = 1 }).ToHtml(), out var solid) ? solid with { A = color.A } : color;
        }

        public void Visit(Node node)
        {
            if (node is Control control) Paint(control);
            foreach (var child in node.GetChildren(true)) Visit(child);
        }

        private void Paint(Control control)
        {
            foreach (var name in BoxNames)
                if (control.HasThemeStyleboxOverride(name)) Box(control.GetThemeStylebox(name), HeldBoxes.Contains(name), name);
            foreach (var name in ColorNames)
                if (control.HasThemeColorOverride(name)) control.AddThemeColorOverride(name, Of(control.GetThemeColor(name)));
            // MatchStyle.Label carries size and colour in a small theme of its own.
            if (control is Label { Theme: { } theme } && _done.Add(theme.GetInstanceId()) && theme.HasColor("font_color", "Label"))
                theme.SetColor("font_color", "Label", Of(theme.GetColor("font_color", "Label")));
            if (control.HasThemeFontOverride("font") && control.GetThemeFont("font") is FontVariation { BaseFont: { } face } title
                && face.ResourcePath == _from.TitleFont && _done.Add(title.GetInstanceId()) && GD.Load<Font>(_to.TitleFont) is { } other)
                title.BaseFont = other;
            switch (control)
            {
                case ColorRect plain: plain.Color = Of(plain.Color); break;
                case NinePatchRect { Texture: { } rim } frame when Drawn(rim) is { } drawn: frame.Texture = drawn; break;
                case TextureRect { Texture: GradientTexture2D { Gradient: { } gradient } } when _done.Add(gradient.GetInstanceId()):
                    gradient.Colors = gradient.Colors.Select(color => Of(color)).ToArray(); break;
                case TextureRect { Texture: { } picture } shown when FrontendStyle.SamePicture(picture, _from, _to) is { } painted: shown.Texture = painted; break;
            }
            control.QueueRedraw();
        }

        private void Box(StyleBox? box, bool held, string name)
        {
            if (box is null || !_done.Add(box.GetInstanceId())) return;
            switch (box)
            {
                case StyleBoxFlat flat:
                    flat.BgColor = Of(flat.BgColor); flat.BorderColor = Of(flat.BorderColor, held);
                    if (flat.BorderWidthBottom == MatchStyle.Line(name, _from) && flat.BorderWidthTop == 1) flat.BorderWidthBottom = MatchStyle.Line(name, _to);
                    break;
                case StyleBoxLine line: line.Color = Of(line.Color); break;
                case StyleBoxTexture { Texture: { } drawn } frame when Drawn(drawn) is { } other: frame.Texture = other; break;
            }
        }

        private Texture2D? Drawn(Texture2D texture) => FrontendStyle.SameFrame(texture, _from, _to);
    }
}

/// <summary>A look's most used colours as Godot values.</summary>
internal sealed class LookColors(UiPalette look)
{
    public UiPalette Look { get; } = look;
    public readonly Color Night = new(look.Night), Lead = new(look.Lead), Quiet = new(look.Quiet), Grove = new(look.Grove),
        Seam = new(look.Seam), Recess = new(look.Recess), Focus = new(look.Focus);
    public readonly Color Ink = new(look.Ink), Panel = new(look.Panel), Gold = new(look.Gold), Text = new(look.Text),
        Muted = new(look.Muted), Mint = new(look.Mint), Press = new(look.Press), Danger = new(look.Danger), Edge = new(look.Edge);
}
