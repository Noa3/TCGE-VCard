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
    public const float TileHeight = 66;
    private const float Pad = 14, Step = 32, CountWidth = 36, Edge = 8, StepTop = 31;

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
        AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        FrontendStyle.StyleEntry(this);
        Minus = StepButton("−", Step); Minus.Name = "Minus"; Minus.Visible = false;
        Plus = StepButton("+", Step); Plus.Name = "Plus";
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


    // The name stays the tooltip text the checks and tours read; a marked card adds why it is marked.
    public override string _GetTooltip(Vector2 atPosition) => TooltipText;

    private void PlaceSteps()
    {
        Plus.Position = new Vector2(Size.X - Edge - Step, StepTop);
        Minus.Position = new Vector2(Size.X - Edge - Step - CountWidth - Step, StepTop);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (Definition is null || Disabled) return;
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
                RemoveRequested?.Invoke(this); AcceptEvent(); break;
            case InputEventKey { Pressed: true, Keycode: Key.Plus or Key.KpAdd or Key.Equal }:
                AddRequested?.Invoke(this); AcceptEvent(); break;
            case InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract }:
                RemoveRequested?.Invoke(this); AcceptEvent(); break;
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
        var stepsLeft = Size.X - Edge - Step - (count.Length > 0 || Copies > 0 ? CountWidth + Step : 0);
        // A card no copy is taken of says why on its second line; its numbers would only crowd that out.
        var stats = refused ? null : _stats;
        var statsWidth = stats is null ? 0 : font.GetStringSize(stats, HorizontalAlignment.Left, -1, 13).X;
        var second = refused ? _refusal : _types;
        if (!Mathf.IsEqualApprox(_fittedWidth, Size.X))
        {
            _fittedWidth = Size.X;
            _fittedName = DeckCardPaint.Fit(bold, card.Name, 16, Size.X - Pad - 10 - (costWidth > 0 ? costWidth + 8 : 0)
                - (markWidth > 0 ? markWidth + 6 : 0));
            _fittedTypes = DeckCardPaint.Fit(font, second, 13, stepsLeft - 8 - Pad - (statsWidth > 0 ? statsWidth + 10 : 0));
        }
        if (Copies > 0) DrawRect(new Rect2(Vector2.Zero, Size), new Color(MatchStyle.Mint, .07f));
        DrawRect(new Rect2(0, 0, 5, Size.Y), refused ? new Color(_stripe, .4f) : _stripe);
        DrawString(bold, new Vector2(Pad, 25), _fittedName, HorizontalAlignment.Left, -1, 16, refused ? MatchStyle.Muted : MatchStyle.Text);
        if (costWidth > 0) DeckCardPaint.DrawCost(this, font, _cost, Size.X - 10, 10, 17);
        DrawString(font, new Vector2(Pad, 52), _fittedTypes, HorizontalAlignment.Left, -1, 13, refused ? MatchStyle.Danger : MatchStyle.Muted);
        if (stats is not null)
            DrawString(font, new Vector2(stepsLeft - 8 - statsWidth, 52), stats, HorizontalAlignment.Left, -1, 13, MatchStyle.Text);
        if (count.Length > 0)
            DrawString(bold, new Vector2(Size.X - Edge - Step - CountWidth, StepTop + 22), count, HorizontalAlignment.Center, CountWidth, 15,
                Restricted || (Limit is { } cap && Copies > cap) ? MatchStyle.Danger : MatchStyle.Gold);
    }
}
