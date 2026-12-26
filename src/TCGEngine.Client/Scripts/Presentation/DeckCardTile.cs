// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// One card of the catalogue as a compact tile: what it is, what it costs, how many copies the deck holds and
/// whether the format holds it back.
/// </summary>
/// <remarks>
/// <para>
/// <b>Drawn, not composed.</b> A search shows up to a hundred of these and redraws them on each search, so
/// a tile is one control that paints its text and keeps two small step buttons. A tile is rebound to another
/// card instead of being replaced.
/// </para>
/// <para>
/// <b>It asks, the screen acts.</b> A press selects, the step buttons and the right mouse button raise
/// <see cref="AddRequested"/> and <see cref="RemoveRequested"/>; whether a copy is added is the deck builder's
/// answer, not the tile's.
/// </para>
/// </remarks>
public partial class DeckCardTile : Button
{
    // Under a thumb the steps are as high as the tile, beside the name instead of below it.
    private static readonly bool Big = DeviceUi.IsMobile;
    public static readonly float TileHeight = Big ? 84 : 66;
    /// <summary>The narrowest tile that still shows a name beside its steps.</summary>
    public static readonly float TileWidth = Big ? 330 : 240;
    /// <summary>The size a tile's picture is kept in.</summary>
    internal static readonly Vector2I ArtSize = new(264, 96);
    private const float Pad = 14, CountWidth = 36, Edge = 8;
    private static readonly Vector2 Step = Big ? new(52, 64) : new(32, 32);
    private static readonly float StepTop = Big ? (TileHeight - Step.Y) / 2 : 31;

    /// <summary>The card shown, or nothing while the tile waits to be bound.</summary>
    public CardDefinition? Definition { get; private set; }
    /// <summary>Copies the rules hold against the limit: of this card, or of its name where the game counts by name.</summary>
    public int Copies { get; private set; }
    /// <summary>Copies of this very printing in the deck: what the minus gives back.</summary>
    public int Held { get; private set; }
    /// <summary>Most copies the deck source accepts; <c>null</c> without a cap.</summary>
    public int? Limit { get; private set; }
    /// <summary>Whether the card is held below what the format allows an ordinary card.</summary>
    public bool Restricted { get; private set; }
    public Button Plus { get; }
    public Button Minus { get; }

    public event Action<DeckCardTile>? AddRequested;
    public event Action<DeckCardTile>? RemoveRequested;
    /// <summary>A key that rolls the list: a page, or one of its ends.</summary>
    public event Action<Key>? RollRequested;

    /// <summary>Whether the last press began on a step button, which has already answered it.</summary>
    internal bool PressedOnStep { get; private set; }

    /// <summary>The picture behind the tile's right half (<see cref="DeckRowArt"/>); null for none.</summary>
    public Texture2D? Art { get => _art; set { if (_art == value) return; _art = value; QueueRedraw(); } }

    private Texture2D? _art;
    private string[] _cost = Array.Empty<string>();
    private string _types = "", _refusal = "", _fittedName = "", _fittedTypes = "";
    private string? _stats;
    private Color _stripe;
    private float _fittedWidth = -1;
    private bool _printing;
    private string? _gameId;


    /// <summary>Words the tile resolved itself, in the language that was just chosen.</summary>
    public void RefreshLanguage()
    {
        if (Definition is not { } card || !DeckSections.IsVCard(_gameId)) return;
        _types = DeckCardPaint.TypeLine(_gameId, card, _printing);
        _fittedWidth = -1;
        QueueRedraw();
    }

    public DeckCardTile()
    {
        ToggleMode = true;
        ClipContents = true;
        CustomMinimumSize = new Vector2(0, TileHeight);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        // The list below takes what the tile has no use for: a swipe rolls it.
        MouseFilter = MouseFilterEnum.Pass;
        AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        FrontendStyle.StyleEntry(this);
        Minus = StepButton("−", Step.X); Minus.Name = "Minus"; Minus.Visible = false;
        Plus = StepButton("+", Step.X); Plus.Name = "Plus";
        foreach (var step in new[] { Minus, Plus })
        {
            step.CustomMinimumSize = step.Size = Step;
            if (Big) step.AddThemeFontSizeOverride("font_size", 26);
            if (DeviceUi.Touch) step.MouseFilter = MouseFilterEnum.Pass;
        }
        AddChild(Minus); AddChild(Plus);
        Plus.Pressed += () => AddRequested?.Invoke(this);
        Minus.Pressed += () => RemoveRequested?.Invoke(this);
        Resized += PlaceSteps;
    }

    internal static Button StepButton(string text, float size)
    {
        var button = new Button
        {
            Text = text, CustomMinimumSize = new Vector2(size, size), Size = new Vector2(size, size),
            // The tile or row keeps the keyboard; + and - on it reach these.
            FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
            AutoTranslateMode = AutoTranslateModeEnum.Disabled,
        };
        button.AddThemeFontSizeOverride("font_size", 17);
        FrontendStyle.StyleStep(button);
        return button;
    }

    /// <summary>Binds the tile to a card of the given game.</summary>
    /// <param name="printing">Name the set and number, for a list that shows every printing of a card.</param>
    public void SetCard(string? gameId, CardDefinition definition, bool printing = false)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (ReferenceEquals(Definition, definition) && _printing == printing && _gameId == gameId) return;
        Definition = definition; _printing = printing;
        _cost = DeckCardPaint.CostSymbols(gameId, definition);
        _gameId = gameId;
        _types = DeckCardPaint.TypeLine(gameId, definition, printing);
        _stats = DeckCardPaint.Stats(gameId, definition);
        _stripe = DeckCardPaint.Stripe(gameId, definition);
        _fittedWidth = -1;
        TooltipText = definition.Name;
        QueueRedraw();
    }

    /// <summary>Shows how many copies the deck holds and what the format allows.</summary>
    /// <param name="copies">The copies counted against the limit; with reprints in the deck, those of the name.</param>
    /// <param name="held">The copies of this printing.</param>
    /// <param name="refusal">The words shown instead of the types when the card is not allowed at all.</param>
    public void SetCount(int copies, int held, int? limit, bool restricted, string refusal)
    {
        if (Copies == copies && Held == held && Limit == limit && Restricted == restricted && _refusal == refusal) return;
        Copies = copies; Held = held; Limit = limit; Restricted = restricted; _refusal = refusal;
        Minus.Visible = held > 0;
        Plus.Disabled = limit is { } cap && copies >= cap;
        _fittedWidth = -1;
        QueueRedraw();
    }


    /// <summary>The gap to the next tile belongs to this one: a finger that lands there means a card, not nothing.</summary>
    public override bool _HasPoint(Vector2 point) => new Rect2(Vector2.Zero, Size).Grow(DeckTileGrid.Gap / 2).HasPoint(point);

    /// <summary>Lets go of a press or a finger: the tile is about to show another card.</summary>
    internal void ForgetPress()
    {
        foreach (var button in new Button[] { this, Plus, Minus })
            if (!button.Disabled) { button.Disabled = true; button.Disabled = false; }
    }

    // The name stays the tooltip text the checks and tours read; a marked card adds why it is marked.
    public override string _GetTooltip(Vector2 atPosition) => TooltipText;

    private void PlaceSteps()
    {
        Plus.Position = new Vector2(Size.X - Edge - Step.X, StepTop);
        Minus.Position = new Vector2(Size.X - Edge - Step.X - CountWidth - Step.X, StepTop);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true })
        {
            var at = @event is InputEventScreenTouch touch ? touch.Position : ((InputEventMouseButton)@event).Position;
            PressedOnStep = Plus.GetRect().HasPoint(at) || Minus.Visible && Minus.GetRect().HasPoint(at);
        }
        else if (@event is InputEventKey) PressedOnStep = false;
        if (Definition is null || Disabled) return;
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
                RemoveRequested?.Invoke(this); AcceptEvent(); break;
            case InputEventKey { Pressed: true, Keycode: Key.Plus or Key.KpAdd or Key.Equal }:
                AddRequested?.Invoke(this); AcceptEvent(); break;
            case InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract }:
                RemoveRequested?.Invoke(this); AcceptEvent(); break;
            case InputEventKey { Pressed: true, Keycode: Key.Pageup or Key.Pagedown or Key.Home or Key.End } key:
                RollRequested?.Invoke(key.Keycode); AcceptEvent(); break;
        }
    }

    /// <summary>The count between the step buttons: copies against the limit, or the limit alone when it is a restriction.</summary>
    private string CountText() => Copies > 0
        ? Limit is { } cap ? FormattableString.Invariant($"{Copies}/{cap}") : Copies.ToString(CultureInfo.InvariantCulture)
        : Restricted && Limit is > 0 ? FormattableString.Invariant($"0/{Limit}") : "";

    public override void _Draw()
    {
        if (Definition is not { } card) return;
        var font = GetThemeFont("font");
        var bold = DeckCardPaint.Bold(this);
        var refused = Limit == 0;
        var costWidth = DeckCardPaint.CostWidth(_cost, 17);
        var markWidth = 0f;
        var count = CountText();
        var stepsLeft = Size.X - Edge - Step.X - (count.Length > 0 || Copies > 0 ? CountWidth + Step.X : 0);
        // Where the first line ends: the tile's edge, or the steps when they stand beside it.
        var lineEnd = Big ? stepsLeft - 8 : Size.X - 10;
        int nameSize = Big ? 18 : 16, typeSize = Big ? 14 : 13; float nameLine = Big ? 36 : 25, typeLine = Big ? 62 : 52;
        // A card no copy is taken of says why on its second line; its numbers would only crowd that out.
        var stats = refused ? null : _stats;
        var statsWidth = stats is null ? 0 : font.GetStringSize(stats, HorizontalAlignment.Left, -1, typeSize).X;
        var second = refused ? _refusal : _types;
        if (!Mathf.IsEqualApprox(_fittedWidth, Size.X))
        {
            _fittedWidth = Size.X;
            _fittedName = DeckCardPaint.Fit(bold, card.Name, nameSize, lineEnd - Pad - (costWidth > 0 ? costWidth + 8 : 0)
                - (markWidth > 0 ? markWidth + 6 : 0));
            _fittedTypes = DeckCardPaint.Fit(font, second, typeSize, stepsLeft - 8 - Pad - (statsWidth > 0 ? statsWidth + 10 : 0));
        }
        DrawArt(refused);
        if (Copies > 0) DrawRect(new Rect2(Vector2.Zero, Size), new Color(MatchStyle.Mint, _art is null ? .07f : .12f));
        DrawRect(new Rect2(0, 0, 5, Size.Y), refused ? new Color(_stripe, .4f) : _stripe);
        void Line(Font face, Vector2 at, string text, int size, Color tone, HorizontalAlignment align = HorizontalAlignment.Left, float width = -1)
        {
            if (_art is not null) DrawStringOutline(face, at, text, align, width, size, 6, new Color(UiLook.Now.TileShade + "e0"));
            DrawString(face, at, text, align, width, size, tone);
        }
        Line(bold, new Vector2(Pad, nameLine), _fittedName, nameSize, refused ? MatchStyle.Muted : MatchStyle.Text);
        if (costWidth > 0) DeckCardPaint.DrawCost(this, font, _cost, lineEnd, nameLine - 15, 17);
        Line(font, new Vector2(Pad, typeLine), _fittedTypes, typeSize, refused ? MatchStyle.Danger : _art is null ? MatchStyle.Muted : MatchStyle.Text);
        if (stats is not null) Line(font, new Vector2(stepsLeft - 8 - statsWidth, typeLine), stats, typeSize, MatchStyle.Text);
        if (count.Length > 0)
            Line(bold, new Vector2(Size.X - Edge - Step.X - CountWidth, StepTop + Step.Y / 2 + 6), count, Big ? 18 : 15,
                Restricted || (Limit is { } cap && Copies > cap) ? MatchStyle.Danger : MatchStyle.Gold, HorizontalAlignment.Center, CountWidth);
    }

    // Clear at the name, strongest in the middle and calmer again under the steps, as on the deck's rows.
    private void DrawArt(bool faint)
    {
        if (_art is null) return;
        var height = Size.Y - 4; var width = Math.Min(height * _art.GetWidth() / _art.GetHeight(), Size.X * .75f);
        var end = Size.X - 3; var start = end - width; var knee = start + width * .5f; var strength = faint ? .35f : 1;
        var cut = (1 - width / (height * _art.GetWidth() / _art.GetHeight())) / 2;
        void Part(float from, float to, float a, float b)
        {
            float U(float x) => cut + (x - start) / width * (1 - 2 * cut);
            Vector2[] shape = [new(from, 2), new(to, 2), new(to, 2 + height), new(from, 2 + height)];
            Color[] tones = [Colors.White with { A = a }, Colors.White with { A = b }, Colors.White with { A = b }, Colors.White with { A = a }];
            Vector2[] sample = [new(U(from), 0), new(U(to), 0), new(U(to), 1), new(U(from), 1)];
            DrawPolygon(shape, tones, sample, _art);
        }
        Part(start, knee, 0, .68f * strength); Part(knee, end, .68f * strength, .42f * strength);
    }
}
