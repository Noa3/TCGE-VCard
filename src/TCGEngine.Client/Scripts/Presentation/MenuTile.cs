// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A menu entry with a picture of where it leads. It is an ordinary button, so keyboard, focus and disabling work as
/// everywhere else; the picture moves a little closer while the pointer or the keyboard is on it.
/// </summary>
public partial class MenuTile : Button
{
    private const float Rest = 1f, Near = 1.06f;
    private readonly string _title = "", _detail = "";
    private readonly int _size = 30;
    private readonly TextureRect _picture = null!, _shade = null!;
    private readonly NinePatchRect _rim = null!, _lit = null!;
    private readonly MarginContainer _copy = null!;
    private Tween? _tween;
    private bool _near;
    private Label? _mark;
    private Func<string> _markText = () => "";
    private bool _markDone;

    /// <summary>
    /// For a tile about as high as it is wide: the words stand under the picture's subject, which these pictures have on
    /// their right, instead of beside it. Set before the tile enters the tree.
    /// </summary>
    public bool WordsBelow { get; set; }

    public MenuTile() { }

    /// <param name="picture">A file name in <c>Assets/UI/Menu</c>.</param>
    /// <param name="title">Catalogue key or product name, drawn in the title face.</param>
    /// <param name="detail">Catalogue key of the line below it; empty for none.</param>
    public MenuTile(string name, string picture, string title, string detail, int size = 30)
    {
        Name = name; _title = title; _detail = detail; _size = size;
        ClipContents = true; MouseDefaultCursorShape = CursorShape.PointingHand;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _picture = FrontendStyle.Picture(picture);
        _shade = FrontendStyle.Wash([new Color(UiLook.Now.TileShade + "f0"), new Color(UiLook.Now.TileShade + "c0"), new Color(UiLook.Now.TileShade + "00")], [0f, UiLook.Now.TileShadeReach, Math.Min(1f, UiLook.Now.TileShadeReach + .42f)],
            Vector2.Zero, Vector2.Right);
        _rim = FrontendStyle.PictureRim("picture"); _lit = FrontendStyle.PictureRim("picture-hover");
        _copy = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
    }

    public override void _Ready()
    {
        if (_title.Length == 0) return;
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
        {
            using var empty = new StyleBoxEmpty();
            AddThemeStyleboxOverride(state, empty);
        }
        if (WordsBelow && _shade.Texture is GradientTexture2D { Gradient: { } wash } shade)
        {
            shade.FillFrom = Vector2.Zero; shade.FillTo = Vector2.Down;
            wash.Offsets = [.30f, .62f, 1f]; wash.Colors = [new Color(UiLook.Now.TileShade + "00"), new Color(UiLook.Now.TileShade + "d0"), new Color(UiLook.Now.TileShade + "fa")];
        }
        foreach (var layer in new Control[] { _picture, _shade, _copy, _rim, _lit })
        { AddChild(layer); layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); }
        _lit.Modulate = new Color(1, 1, 1, 0);
        _copy.AddThemeConstantOverride("margin_left", 24);
        foreach (var side in new[] { "margin_top", "margin_bottom" }) _copy.AddThemeConstantOverride(side, 14);
        var lines = FrontendStyle.Column(3); lines.Alignment = BoxContainer.AlignmentMode.End; lines.MouseFilter = MouseFilterEnum.Ignore;
        _copy.AddChild(lines);
        _heading = FrontendStyle.Heading(_title, _size, true); lines.AddChild(_heading);
        if (_detail.Length > 0) lines.AddChild(FrontendStyle.Text(_detail, 15, new Color(UiLook.Now.Detail), true));
        _mark = FrontendStyle.Text("", 16, MatchStyle.Mint, false);
        _mark.Name = "Mark"; _mark.AutoTranslateMode = AutoTranslateModeEnum.Disabled; _mark.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_mark);
        _mark.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.Minsize, 14);
        _mark.HorizontalAlignment = HorizontalAlignment.Right;
        ShowMark();
        Describe();
        MouseEntered += Follow; MouseExited += Follow; FocusEntered += Follow; FocusExited += Follow;
        Resized += Fit; Fit();
    }

    /// <summary>A small line in the tile's top-right corner: its length, and a tick once it is done (already translated text).</summary>
    public void SetMark(Func<string> text, bool done)
    {
        _markText = text; _markDone = done;
        ShowMark();
    }

    private void ShowMark()
    {
        if (_mark is null) return;
        var text = _markText();
        _mark.Text = (_markDone ? "✓ " : "") + text;
        _mark.AddThemeColorOverride("font_color", _markDone ? MatchStyle.Gold : MatchStyle.Mint);
        _mark.Visible = text.Length > 0;
        _mark.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.Minsize, 14);
    }

    // The words stay on the picture's quiet side.
    private void Fit()
    {
        if (WordsBelow && _picture.Texture is { } art && Size.Y > 0)
        {
            var width = Math.Max(Size.X, Size.Y * art.GetWidth() / art.GetHeight());
            _picture.SetAnchorsPreset(LayoutPreset.TopLeft); _picture.Size = new Vector2(width, Size.Y); _picture.Position = new Vector2(Size.X - width, 0);
        }
        _picture.PivotOffset = _picture.Size * new Vector2(.7f, .5f);
        _copy.AddThemeConstantOverride("margin_right", Size.X > 420 ? (int)(Size.X * .3f) : 14);
        FitTitle();
    }

    private Label? _heading;

    /// <summary>Makes the title smaller until its longest word fits on one line: a word is never broken.</summary>
    private void FitTitle()
    {
        if (_heading is null || Size.X <= 0) return;
        var room = Size.X - 24 - (Size.X > 420 ? Size.X * .3f : 14) - 4;
        var text = UiLocalization.Text(_title);
        if (_heading.Uppercase) text = text.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
        var font = _heading.GetThemeFont("font");
        var words = text.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var size = _size;
        while (size > 11 && words.Any(word => font.GetStringSize(word, HorizontalAlignment.Left, -1, size).X > room)) size--;
        _heading.AddThemeFontSizeOverride("font_size", size);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && _title.Length > 0) { Describe(); ShowMark(); FitTitle(); }
        if (what == NotificationDraw && _title.Length > 0) Modulate = Disabled ? new Color(.55f, .58f, .57f) : Colors.White;
    }

    // The captions are labels of their own, so the button says them itself to a screen reader.
    private void Describe() => AccessibilityName = _detail.Length == 0 ? UiLocalization.Text(_title)
        : UiLocalization.Text(_title) + ", " + UiLocalization.Text(_detail);

    private void Follow()
    {
        var near = !Disabled && (IsHovered() || HasFocus());
        if (near == _near) return;
        _near = near; _tween?.Kill();
        var scale = Vector2.One * (near ? Near : Rest);
        if (!UiMotion.Enabled) { _lit.Modulate = new Color(1, 1, 1, near ? 1 : 0); return; }
        _tween = CreateTween().SetParallel();
        _tween.TweenProperty(_picture, "scale", scale, .35f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _tween.TweenProperty(_lit, "modulate:a", near ? 1f : 0f, UiMotion.Panel);
    }
}
