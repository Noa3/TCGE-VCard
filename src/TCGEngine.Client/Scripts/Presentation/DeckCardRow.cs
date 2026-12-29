// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// One card of the deck as a list row: copies, name, printed cost, and the two step buttons.
/// </summary>
/// <remarks>
/// A row whose card the format refuses, or holds in more copies than it allows, is drawn as a problem and
/// carries the reason as its tooltip. The reason comes from the screen; the row decides nothing.
/// </remarks>
public partial class DeckCardRow : Button
{
    private static readonly bool Big = DeviceUi.IsMobile;
    public static readonly float RowHeight = Big ? 54 : 36;
    private static readonly float Step = Big ? 46 : 26;
    private const float Edge = 10, CountWidth = 34;

    public CardDefinition Definition { get; }
    public int Copies { get; }
    /// <summary>Why the format does not accept this row as it is; empty when it does.</summary>
    public string Problem { get; }
    public Button Plus { get; }
    public Button Minus { get; }

    /// <summary>
    /// The finish of the deck's copies of this printing (<see cref="CardFinish"/>); a foil or etched row shows a
    /// sheen on its colour stripe and says the finish in its tooltip.
    /// </summary>
    public string Finish
    {
        get => _finish;
        init
        {
            _finish = CardFinish.SanitizeCopy(value);
            if (_finish.Length > 0)
                TooltipText += " · " + DeckBuilderScreen.FinishName(_finish);
        }
    }

    private readonly string _finish = CardFinish.None;

    public event Action<DeckCardRow>? AddRequested;
    public event Action<DeckCardRow>? RemoveRequested;

    /// <summary>Whether the last press began on a step button, which has already answered it.</summary>
    internal bool PressedOnStep { get; private set; }

    private readonly string[] _cost;
    private readonly Color _stripe;
    private readonly bool _steps;
    private readonly string _tag;
    private string _fittedName = "";
    private float _fittedWidth = -1;



    // The name (or the problem) stays the tooltip text; a marked card adds why it is marked.
    public override string _GetTooltip(Vector2 atPosition) => TooltipText;

    /// <param name="steps">False for a row that is changed elsewhere, such as the leader card.</param>
    public DeckCardRow(string? gameId, CardDefinition definition, int copies, string problem, bool steps = true)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition; Copies = copies; Problem = problem ?? ""; _steps = steps;
        _cost = DeckCardPaint.CostSymbols(gameId, definition);
        _stripe = DeckCardPaint.Stripe(gameId, definition);
        _tag = DeckCardPaint.RowTag(gameId, definition);
        ToggleMode = true;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Pass; // a swipe rolls the list below
        CustomMinimumSize = new Vector2(0, RowHeight);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        TooltipText = Problem.Length > 0 ? Problem : definition.Name;
        FrontendStyle.StyleEntry(this);
        Minus = DeckCardTile.StepButton("−", Step); Minus.Name = "Minus";
        Plus = DeckCardTile.StepButton("+", Step); Plus.Name = "Plus";
        foreach (var step in new[] { Minus, Plus }) 
        {
            step.Visible = steps; AddChild(step);
            if (Big) step.AddThemeFontSizeOverride("font_size", 24);
            if (DeviceUi.Touch) step.MouseFilter = MouseFilterEnum.Pass;
        }
        Plus.Pressed += () => AddRequested?.Invoke(this);
        Minus.Pressed += () => RemoveRequested?.Invoke(this);
        Resized += PlaceSteps;
    }

    private void PlaceSteps()
    {
        var top = (Size.Y - Step) / 2;
        Plus.Position = new Vector2(Size.X - Edge - Step, top);
        Minus.Position = new Vector2(Size.X - Edge - Step - 4 - Step, top);
        SyncHolo();
        QueueRedraw();
    }

    private Texture2D? _art;
    private VCardHoloLight? _holo;

    /// <summary>The foil of this row's copies; an ordinary copy has one where the real card is only printed as holo.</summary>
    private VCardHoloLook CopyLook => _finish.Length > 0 ? VCardVersions.LookOf(_finish)
        : Definition.Id.StartsWith("vcard:", StringComparison.Ordinal) ? VCardVersions.LookOfOrdinary(VCardCatalog.Shared.Find(Definition.Id)) : VCardHoloLook.None;

    // The light of a card version over the picture strip; a row without a picture shows it on its colour stripe alone.
    private void SyncHolo()
    {
        var look = _art is null || VCardHoloSettings.Level <= VCardHoloLooks.Off || VCardHoloSettings.Quality <= 0
            ? VCardHoloLook.None : CopyLook;
        if (look == VCardHoloLook.None && _holo is null) return;
        if (_holo is null) { _holo = new VCardHoloLight { Name = "Holo" }; AddChild(_holo); MoveChild(_holo, 0); }
        var width = Math.Min((Size.Y - 4) * (_art?.GetWidth() ?? 1) / (_art?.GetHeight() ?? 1), Size.X * .62f);
        _holo.Show(look, new Rect2(Size.X - 3 - width, 2, width, Size.Y - 4), null, default, new Vector2(-.1f, 1.1f), row: true);
    }

    /// <summary>The strip of the card's picture behind the right part of the row (<see cref="DeckRowArt"/>); null for none.</summary>
    public Texture2D? Art { get => _art; set { if (_art == value) return; _art = value; SyncHolo(); QueueRedraw(); } }

    private void DrawArt()
    {
        if (_art is null) return;
        var height = Size.Y - 4; var width = Math.Min(height * _art.GetWidth() / _art.GetHeight(), Size.X * .62f);
        var end = Size.X - 3; var start = end - width; var knee = start + width * .45f;
        var share = width / (height * _art.GetWidth() / _art.GetHeight());
        // Clear at the name, strongest in the middle, calmer again under the step buttons.
        void Part(float from, float to, float a, float b)
        {
            float U(float x) => 1 - share + (x - start) / width * share;
            Vector2[] shape = [new(from, 2), new(to, 2), new(to, 2 + height), new(from, 2 + height)];
            Color[] tones = [Colors.White with { A = a }, Colors.White with { A = b }, Colors.White with { A = b }, Colors.White with { A = a }];
            Vector2[] sample = [new(U(from), 0), new(U(to), 0), new(U(to), 1), new(U(from), 1)];
            DrawPolygon(shape, tones, sample, _art);
        }
        Part(start, knee, 0, .82f); Part(knee, end, .82f, .5f);
    }

    /// <summary>The gap to the next row belongs to this one.</summary>
    public override bool _HasPoint(Vector2 point) => new Rect2(Vector2.Zero, Size).GrowIndividual(0, 3, 0, 3).HasPoint(point);

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true } or InputEventScreenTouch { Pressed: true })
        {
            var at = @event is InputEventScreenTouch touch ? touch.Position : ((InputEventMouseButton)@event).Position;
            PressedOnStep = _steps && (Plus.GetRect().HasPoint(at) || Minus.GetRect().HasPoint(at));
        }
        else if (@event is InputEventKey) PressedOnStep = false;
        if (!_steps || Disabled) return;
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
            case InputEventKey { Pressed: true, Keycode: Key.Minus or Key.KpSubtract or Key.Delete }:
                RemoveRequested?.Invoke(this); AcceptEvent(); break;
            case InputEventKey { Pressed: true, Keycode: Key.Plus or Key.KpAdd or Key.Equal }:
                AddRequested?.Invoke(this); AcceptEvent(); break;
        }
    }

    public override void _Draw()
    {
        var font = GetThemeFont("font");
        var bold = DeckCardPaint.Bold(this);
        var right = Size.X - Edge - (_steps ? Step + 4 + Step + 8 : 4);
        var costWidth = DeckCardPaint.CostWidth(_cost, 15);
        var markWidth = 0f;
        var left = CountWidth + 14;
        // A row of a game with versions ends in its level and number: several rows can carry one name.
        var tagWidth = _tag.Length == 0 ? 0 : font.GetStringSize(_tag, HorizontalAlignment.Left, -1, 13).X;
        if (!Mathf.IsEqualApprox(_fittedWidth, Size.X))
        {
            _fittedWidth = Size.X;
            _fittedName = DeckCardPaint.Fit(font, Definition.Name, 15, right - left - (costWidth > 0 ? costWidth + 8 : 0) - (tagWidth > 0 ? tagWidth + 10 : 0)
                - (markWidth > 0 ? markWidth + 6 : 0));
        }
        var baseline = Size.Y / 2 + 6;
        var bad = Problem.Length > 0;
        DrawArt();
        DrawString(bold, new Vector2(0, baseline), Copies.ToString(System.Globalization.CultureInfo.InvariantCulture),
            HorizontalAlignment.Center, CountWidth, 16, bad ? MatchStyle.Danger : MatchStyle.Gold);
        DrawRect(new Rect2(CountWidth, 5, 4, Size.Y - 10), _stripe);
        if (CopyLook != VCardHoloLook.None || (_finish.Length > 0 && !CardFinish.IsVersion(_finish)))
        {
            // A foil copy: the stripe catches light, in the colours the foil effect uses.
            var sheen = _finish == CardFinish.Etched
                ? new[] { new Color("d9c48a"), new Color("f2e6c4"), new Color("b9a46d") }
                : new[] { new Color("ff9ad5"), new Color("ffe58a"), new Color("8af0ff"), new Color("b79aff") };
            var height = (Size.Y - 10) / sheen.Length;
            for (var band = 0; band < sheen.Length; band++)
                DrawRect(new Rect2(CountWidth, 5 + band * height, 4, height), sheen[band]);
        }
        if (_art is not null)
        {
            DrawStringOutline(font, new Vector2(left, baseline), _fittedName, HorizontalAlignment.Left, -1, 15, 6, new Color(UiLook.Now.TileShade + "d8"));
            if (tagWidth > 0) DrawStringOutline(font, new Vector2(right - tagWidth, baseline - 1), _tag, HorizontalAlignment.Left, -1, 13, 6, new Color(UiLook.Now.TileShade + "e8"));
        }
        DrawString(font, new Vector2(left, baseline), _fittedName, HorizontalAlignment.Left, -1, 15, bad ? MatchStyle.Danger : MatchStyle.Text);
        if (costWidth > 0) DeckCardPaint.DrawCost(this, font, _cost, right, (Size.Y - 15) / 2, 15);
        if (tagWidth > 0) DrawString(font, new Vector2(right - tagWidth, baseline - 1), _tag, HorizontalAlignment.Left, -1, 13, _art is null ? MatchStyle.Muted : MatchStyle.Text);
    }
}
