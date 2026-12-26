// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>One round button: what it shows and what it is called. No command lives here.</summary>
/// <param name="Icon">A shared glyph or symbol texture owned by its cache, or null for a plain dot.</param>
/// <param name="Tinted">False keeps a symbol's own colours, as for mana.</param>
public sealed record RingItem(CardActionKind Kind, string Caption, Texture2D? Icon, bool Tinted = true);

/// <summary>
/// Round action buttons beside the card a player clicked. Display and input only: the owner decides
/// what a press means and whether it is still allowed.
/// </summary>
public partial class CardActionRing : Control
{
    public const float ButtonSize = 60, Gap = 12;
    private const float CaptionReserve = 46;
    private readonly List<Button> _buttons = new();
    private readonly List<RingItem> _items = new();
    private PanelContainer _caption = null!;
    private Label _captionText = null!;
    private Rect2 _anchor, _bounds;
    private int _hot = -1;
    private bool _above = true;

    public event Action<int>? Chosen;
    public bool IsOpen => Visible && _buttons.Count > 0;
    public IReadOnlyList<Button> Buttons => _buttons;
    public IReadOnlyList<RingItem> Items => _items;
    public string Caption => _caption.Visible ? _captionText.Text : "";
    public bool ReducedMotion { get; set; }

    /// <summary>
    /// Larger buttons with a wide, shining rim that breathes, and a card's only button is named without being touched first:
    /// a finger has no hover that could tell what the symbol does.
    /// </summary>
    public bool Bold
    {
        get => _bold;
        set { if (_bold == value) return; _bold = value; SetProcess(value); }
    }
    private bool _bold;
    private double _time;

    /// <summary>The width of a button; everything on it grows along.</summary>
    public float Diameter
    {
        get => _diameter;
        set => _diameter = Math.Max(ButtonSize, value);
    }
    private float _diameter = ButtonSize;
    private float Grown => _bold ? _diameter / 80 : 1;

    public override void _Ready()
    {
        Name = "ActionRing";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _caption = new PanelContainer { Name = "Caption", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        using (var plate = MatchStyle.Box(new Color(UiLook.Now.RingPlate), MatchStyle.Gold.Darkened(.2f), 10))
        {
            plate.ContentMarginTop = plate.ContentMarginBottom = 6;
            plate.CornerRadiusBottomLeft = plate.CornerRadiusBottomRight = plate.CornerRadiusTopLeft = plate.CornerRadiusTopRight = 9;
            plate.ShadowColor = new Color(0, 0, 0, .5f); plate.ShadowSize = 8; plate.ShadowOffset = new Vector2(0, 3);
            _caption.AddThemeStyleboxOverride("panel", plate);
        }
        _captionText = MatchStyle.Label("", 16);
        _captionText.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _captionText.HorizontalAlignment = HorizontalAlignment.Center;
        _caption.AddChild(_captionText);
        AddChild(_caption);
        Visible = false;
        SetProcess(_bold);
    }

    public override void _Process(double delta)
    {
        if (!IsOpen) { _time = 0; return; }
        _time += delta;
        // It starts once the buttons have arrived, and holds still under the pointer.
        if (ReducedMotion || _time < .35) return;
        for (var index = 0; index < _buttons.Count; index++)
            _buttons[index].Scale = Vector2.One * (index == _hot && _buttons[index].IsHovered() ? 1.06f : 1 + .055f * (.5f - .5f * Mathf.Cos((float)(_time - .35) * 4.2f)));
    }

    /// <param name="anchor">The clicked card on screen, in this control's coordinates.</param>
    /// <param name="bounds">Where buttons may be placed; the ring never leaves it.</param>
    /// <param name="animate">False when the same card's choices are merely refreshed.</param>
    public void Open(Rect2 anchor, Rect2 bounds, IReadOnlyList<RingItem> items, bool animate = true)
    {
        Clear();
        _items.AddRange(items);
        _captionText.AddThemeFontSizeOverride("font_size", _bold ? (int)Math.Min(24, 18 * Grown) : 16);
        _anchor = anchor; _bounds = bounds;
        for (var index = 0; index < items.Count; index++) _buttons.Add(CreateButton(index, items[index]));
        Visible = _buttons.Count > 0;
        NameOnlyButton();
        Layout();
        if (!animate || ReducedMotion) return;
        _time = 0;
        for (var index = 0; index < _buttons.Count; index++)
        {
            var button = _buttons[index];
            button.Scale = Vector2.One * .55f; button.Modulate = new Color(1, 1, 1, 0);
            var tween = button.CreateTween().SetParallel();
            tween.TweenProperty(button, "scale", Vector2.One, .13f).SetDelay(index * .025f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(button, "modulate", Colors.White, .09f).SetDelay(index * .025f);
        }
    }

    /// <summary>Keeps the buttons beside a card that is still moving or lifting.</summary>
    public void Follow(Rect2 anchor, Rect2 bounds)
    {
        if (!IsOpen || _anchor.IsEqualApprox(anchor) && _bounds.IsEqualApprox(bounds)) return;
        _anchor = anchor; _bounds = bounds;
        Layout();
    }

    public void Close()
    {
        Clear();
        Visible = false;
    }

    /// <summary>Whether a point in this control's coordinates lies on the open buttons or their caption.</summary>
    /// <remarks>
    /// The gaps count: a click that narrowly misses a button is still aimed at this card's choices and
    /// must not open the card underneath or put the buttons away. The caption counts for the same reason;
    /// it ignores the pointer only so that it can never take a click meant for a button.
    /// </remarks>
    public bool Covers(Vector2 point)
    {
        if (!IsOpen) return false;
        var strip = new Rect2(_buttons[0].Position, _buttons[0].Size);
        for (var index = 1; index < _buttons.Count; index++)
            strip = strip.Merge(new Rect2(_buttons[index].Position, _buttons[index].Size));
        if (strip.Grow(6).HasPoint(point)) return true;
        return _caption.Visible && new Rect2(_caption.Position, _caption.Size).Grow(4).HasPoint(point);
    }

    /// <summary>What the open buttons and their caption cover, in this control's coordinates; null while closed.</summary>
    public Rect2? Area
    {
        get
        {
            if (!IsOpen) return null;
            var area = _buttons.Select(button => new Rect2(button.Position, button.Size)).Aggregate((all, next) => all.Merge(next));
            return _caption.Visible ? area.Merge(new Rect2(_caption.Position, _caption.Size)) : area;
        }
    }

    private void Clear()
    {
        foreach (var button in _buttons)
        {
            if (!IsInstanceValid(button)) continue;
            // Detach first: a queued button must not receive the click that replaced it.
            if (button.GetParent() == this) RemoveChild(button);
            button.QueueFree();
        }
        _buttons.Clear(); _items.Clear();
        _hot = -1;
        if (_caption is not null) _caption.Visible = false;
    }

    private Button CreateButton(int index, RingItem item)
    {
        var accent = Accent(item.Kind);
        var button = new Button
        {
            Name = $"Ring{index}_{item.Kind}", CustomMinimumSize = new Vector2(Diameter, Diameter),
            Size = new Vector2(Diameter, Diameter), PivotOffset = new Vector2(Diameter, Diameter) / 2,
            MouseDefaultCursorShape = CursorShape.PointingHand, FocusMode = FocusModeEnum.All,
            Icon = item.Icon, ExpandIcon = true, IconAlignment = HorizontalAlignment.Center,
            VerticalIconAlignment = VerticalAlignment.Center, AutoTranslateMode = AutoTranslateModeEnum.Disabled,
            AccessibilityName = item.Caption,
        };
        if (item.Icon is null) button.Text = "•";
        AddDisc(button, "normal", _bold ? accent.Darkened(.72f) with { A = 1 } : new Color(UiLook.Now.RingDisc), accent, _bold ? (int)(6 * Grown) : 2);
        AddDisc(button, "hover", accent.Darkened(.62f) with { A = 1 }, accent.Lightened(.25f), _bold ? 7 : 3);
        AddDisc(button, "pressed", accent.Darkened(.25f), accent.Lightened(.4f), _bold ? 7 : 3);
        AddDisc(button, "hover_pressed", accent.Darkened(.25f), accent.Lightened(.4f), _bold ? 7 : 3);
        AddDisc(button, "disabled", new Color(UiLook.Now.RingDisabled), new Color(UiLook.Now.RingDisabledEdge), 2);
        using (var focus = Disc(Colors.Transparent, MatchStyle.Press, 2))
        {
            focus.DrawCenter = false;
            focus.ExpandMarginLeft = focus.ExpandMarginRight = focus.ExpandMarginTop = focus.ExpandMarginBottom = 4;
            focus.CornerRadiusBottomLeft = focus.CornerRadiusBottomRight = focus.CornerRadiusTopLeft = focus.CornerRadiusTopRight = (int)Diameter;
            button.AddThemeStyleboxOverride("focus", focus);
        }
        // A symbol with colours of its own (mana) is shown as drawn; line glyphs take the UI's ink.
        var ink = item.Tinted ? MatchStyle.Text : Colors.White;
        foreach (var state in new[] { "icon_normal_color", "icon_focus_color" }) button.AddThemeColorOverride(state, ink);
        foreach (var state in new[] { "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color" })
            button.AddThemeColorOverride(state, Colors.White);
        button.AddThemeColorOverride("icon_disabled_color", new Color(UiLook.Now.RingDisabledIcon));
        button.AddThemeConstantOverride("icon_max_width", _bold ? (int)(46 * Grown) : 34);
        button.Pressed += () =>
        {
            if (!IsInstanceValid(this) || !IsInsideTree() || !IsVisibleInTree() || !IsInstanceValid(button)
                || button.GetParent() != this || button.IsQueuedForDeletion() || button.Disabled) return;
            Chosen?.Invoke(index);
        };
        button.MouseEntered += () => SetHot(index, button);
        button.FocusEntered += () => SetHot(index, button);
        button.MouseExited += () => ClearHot(index, button);
        button.FocusExited += () => ClearHot(index, button);
        AddChild(button);
        return button;
    }

    private void NameOnlyButton()
    {
        if (!_bold || _items.Count != 1) return;
        _hot = 0; _captionText.Text = _items[0].Caption; _caption.Visible = true;
    }

    private void SetHot(int index, Button button)
    {
        if (!IsInstanceValid(button) || button.GetParent() != this || index >= _items.Count) return;
        _hot = index;
        _captionText.Text = _items[index].Caption;
        _caption.Visible = true;
        LayoutCaption();
    }

    private void ClearHot(int index, Button button)
    {
        if (_hot != index || !IsInstanceValid(button)) return;
        // Keep the caption while either the pointer or the keyboard still rests on this button.
        if (button.HasFocus() || button.IsHovered()) return;
        _hot = -1; _caption.Visible = false;
        NameOnlyButton();
    }

    private void Layout()
    {
        var count = _buttons.Count;
        if (count == 0) return;
        var bounds = _bounds.HasArea() ? _bounds : new Rect2(Vector2.Zero, Size);
        var width = count * Diameter + (count - 1) * Gap;
        var left = Mathf.Clamp(_anchor.GetCenter().X - width / 2, bounds.Position.X + 6,
            Math.Max(bounds.Position.X + 6, bounds.End.X - width - 6));
        // Prefer the space above the card; a card at the far edge gets its buttons underneath instead.
        _above = _anchor.Position.Y - Gap - Diameter - CaptionReserve >= bounds.Position.Y;
        var top = _above ? _anchor.Position.Y - Gap - Diameter
            : Math.Min(_anchor.End.Y + Gap, bounds.End.Y - Diameter - CaptionReserve);
        var half = (count - 1) / 2f;
        for (var index = 0; index < count; index++)
        {
            // A shallow arc: the middle buttons sit a little further from the card.
            var offset = half <= 0 ? 0 : (index - half) / half;
            var lift = count < 3 ? 0 : 12 * (1 - offset * offset);
            _buttons[index].Position = new Vector2(left + index * (Diameter + Gap), top + (_above ? -lift : lift));
        }
        LayoutCaption();
    }

    private void LayoutCaption()
    {
        if (!_caption.Visible || _hot < 0 || _hot >= _buttons.Count) return;
        var bounds = _bounds.HasArea() ? _bounds : new Rect2(Vector2.Zero, Size);
        _caption.Size = Vector2.Zero; // Shrink back before measuring a shorter caption.
        var size = _caption.GetCombinedMinimumSize();
        var limit = Math.Max(160, Math.Min(520, bounds.Size.X - 12));
        if (size.X > limit)
        {
            _captionText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _captionText.CustomMinimumSize = new Vector2(limit - 24, 0);
            size = _caption.GetCombinedMinimumSize();
        }
        else { _captionText.AutowrapMode = TextServer.AutowrapMode.Off; _captionText.CustomMinimumSize = Vector2.Zero; size = _caption.GetCombinedMinimumSize(); }
        _caption.Size = size;
        var button = _buttons[_hot];
        var x = Mathf.Clamp(button.Position.X + Diameter / 2 - size.X / 2, bounds.Position.X + 6,
            Math.Max(bounds.Position.X + 6, bounds.End.X - size.X - 6));
        var row = _buttons.Min(entry => entry.Position.Y);
        var y = _above ? row - size.Y - 8 : _buttons.Max(entry => entry.Position.Y) + Diameter + 8;
        _caption.Position = new Vector2(x, y);
    }

    /// <summary>Colour by meaning, so an attack never looks like a mana symbol at a glance.</summary>
    public static Color Accent(CardActionKind kind) => kind switch
    {
        CardActionKind.Attack or CardActionKind.Damage => new Color("ff8f6b"),
        CardActionKind.Block => new Color("7fb9ff"),
        CardActionKind.StopAttack or CardActionKind.StopBlock => MatchStyle.Danger,
        CardActionKind.Mana => new Color("e9c46a"),
        CardActionKind.List => MatchStyle.Muted,
        _ => TableGlow.ActionColor,
    };

    private StyleBoxFlat Disc(Color fill, Color border, int width)
    {
        var radius = (int)(Diameter / 2);
        return new StyleBoxFlat
        {
            BgColor = fill, BorderColor = border, CornerDetail = 12,
            BorderWidthLeft = width, BorderWidthRight = width, BorderWidthTop = width, BorderWidthBottom = width,
            CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
            ContentMarginLeft = 13, ContentMarginRight = 13, ContentMarginTop = 13, ContentMarginBottom = 13,
            ShadowColor = _bold ? border with { A = border.A * .42f } : new Color(0, 0, 0, .55f), ShadowSize = _bold ? (int)(18 * Grown) : 7,
            ShadowOffset = new Vector2(0, _bold ? 0 : 3),
        };
    }

    private void AddDisc(Button button, string state, Color fill, Color border, int width)
    {
        // The native control keeps its own reference; release only the factory's temporary wrapper.
        using var style = Disc(fill, border, width);
        button.AddThemeStyleboxOverride(state, style);
    }
}
