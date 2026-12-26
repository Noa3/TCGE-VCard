// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>A card on its way from one list of the workshop to another.</summary>
/// <param name="CardId">The printing that is carried.</param>
/// <param name="Finish">The finish of the row it was taken from; empty for a card of the catalogue.</param>
/// <param name="From">The list it was taken from: one of the constants.</param>
internal sealed record CarriedCard(string CardId, string Finish, string From)
{
    internal const string Catalogue = "catalogue", Deck = "deck", Side = "side";
    private const string Mark = "workshop_card";

    internal Variant ToData() => new Godot.Collections.Dictionary { [Mark] = CardId, ["finish"] = Finish, ["from"] = From };

    internal static CarriedCard? Of(Variant data) =>
        data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary() is var card && card.ContainsKey(Mark)
            ? new CarriedCard(card[Mark].AsString(), card["finish"].AsString(), card["from"].AsString()) : null;
}

/// <summary>
/// Lets a player take a card out of a list and carry it: with the mouse by pulling it, with a finger by pulling it sideways
/// or holding it for a moment. Up and down a finger rolls the list (<see cref="CardTouchRule"/>).
/// </summary>
internal sealed class CardCarry
{
    private readonly Control _owner;
    private readonly Func<Vector2, CarriedCard?> _card;
    private readonly Func<Vector2, Control?> _picture;
    private bool _finger, _decided, _carrying;
    private Vector2 _start, _moved;
    private int _touch;

    internal static void Attach(Control owner, Func<CarriedCard?> card, Func<Control?> picture) => Attach(owner, _ => card(), _ => picture());

    /// <summary>For a control that shows many cards: which one is taken depends on where it was pressed.</summary>
    internal static void Attach(Control owner, Func<Vector2, CarriedCard?> card, Func<Vector2, Control?> picture)
    {
        var carry = new CardCarry(owner, card, picture);
        owner.GuiInput += carry.Input;
        owner.SetDragForwarding(Callable.From<Vector2, Variant>(carry.Pulled), new Callable(), new Callable());
    }

    private CardCarry(Control owner, Func<Vector2, CarriedCard?> card, Func<Vector2, Control?> picture) => (_owner, _card, _picture) = (owner, card, picture);

    // The mouse has no other use for a pull. A finger's pull arrives here as well, before its direction is known.
    private Variant Pulled(Vector2 at)
    {
        if (_finger || _card(at) is not { } card) return default;
        if (_picture(at) is { } picture) _owner.SetDragPreview(picture);
        return card.ToData();
    }

    private void Input(InputEvent input)
    {
        switch (input)
        {
            case InputEventScreenTouch { Index: 0, Pressed: true } press:
                _finger = true; _decided = _carrying = false; _start = press.Position; _moved = Vector2.Zero;
                var touch = ++_touch;
                _owner.GetTree().CreateTimer(CardTouchRule.Hold).Timeout += () =>
                {
                    if (touch == _touch && !_decided && GodotObject.IsInstanceValid(_owner) && _owner.IsVisibleInTree()) Take();
                };
                break;
            case InputEventScreenTouch { Index: 0 }:
                _touch++; _finger = false;
                if (_carrying) { _carrying = false; _owner.AcceptEvent(); }
                break;
            case InputEventScreenDrag { Index: 0 } drag:
                // A carried card is not a swipe: the list stays where it is.
                if (_carrying) { _owner.AcceptEvent(); break; }
                if (_decided) break;
                _moved += drag.Relative;
                switch (CardTouchRule.Of(_moved.X, _moved.Y, Rolls()))
                {
                    case CardTouch.Scroll: _decided = true; break;
                    case CardTouch.Carry: Take(); if (_carrying) _owner.AcceptEvent(); break;
                }
                break;
        }
    }

    private bool Rolls()
    {
        static bool Longer(Godot.Range bar) => bar.MaxValue > bar.Page;
        if (_owner is ItemList names) return Longer(names.GetVScrollBar());
        for (var above = _owner.GetParent(); above is not null; above = above.GetParent())
            if (above is ScrollContainer list) return Longer(list.GetVScrollBar());
        return false;
    }

    private void Take()
    {
        _decided = true;
        if (_card(_start) is not { } card || _owner.GetViewport().GuiIsDragging()) return;
        _carrying = true;
        _owner.ForceDrag(card.ToData(), _picture(_start));
    }
}

/// <summary>
/// The place a carried card can be dropped: it lies over a whole column, but only while a card is under way that the column
/// takes, and says what dropping it there does.
/// </summary>
internal sealed partial class CardDropZone : PanelContainer
{
    private readonly Func<CarriedCard, bool> _takes = _ => false;
    private readonly Action<CarriedCard> _drop = _ => { };
    private readonly Color _tone;
    private readonly string _text = "";
    private readonly Label _line = null!;
    private CarriedCard? _under;
    private Vector2 _at;
    private bool _over;

    public CardDropZone() { }

    internal CardDropZone(string name, string text, Color tone, Func<CarriedCard, bool> takes, Action<CarriedCard> drop)
    {
        Name = name; _takes = takes; _drop = drop; _tone = tone; _text = text;
        Visible = false; MouseFilter = MouseFilterEnum.Stop; ZIndex = 5;
        _line = FrontendStyle.Heading("", 24, true); _line.HorizontalAlignment = HorizontalAlignment.Center;
        // At the top: the carried card would cover it in the middle.
        _line.VerticalAlignment = VerticalAlignment.Top; _line.SizeFlagsVertical = SizeFlags.Fill; _line.MouseFilter = MouseFilterEnum.Ignore;
        _line.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        AddChild(_line);
        Dress(false);
    }

    private void Dress(bool over)
    {
        _over = over;
        var frame = new StyleBoxFlat { BgColor = UiLook.Colors.Recess with { A = over ? .72f : .5f }, BorderColor = _tone with { A = over ? 1 : .6f } };
        frame.SetBorderWidthAll(over ? 4 : 2); frame.SetCornerRadiusAll(10); frame.SetContentMarginAll(24);
        AddThemeStyleboxOverride("panel", frame);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationDragBegin)
        {
            _line.Text = UiLocalization.Text(_text); Dress(false);
            _under = CarriedCard.Of(GetViewport().GuiGetDragData()) is { } card && _takes(card) ? card : null;
            Visible = _under is not null;
        }
        else if (what == NotificationDragEnd)
        {
            var missed = _under; _under = null; Visible = false;
            // The engine looks for the place under the pointer when the pointer moves on after the card was taken. A quick
            // pull during one slow frame has no such move: the card was let go here, and nobody was told.
            if (missed is not null && !IsDragSuccessful() && !Input.IsMouseButtonPressed(MouseButton.Left)
                && GetParent<Control>().GetGlobalRect().HasPoint(_at)) Callable.From(() => { if (_takes(missed)) _drop(missed); }).CallDeferred();
        }
        else if (what == NotificationMouseExit && _over) Dress(false);
    }

    public override void _Input(InputEvent @event)
    {
        if (_under is not null && @event is InputEventMouse mouse) _at = mouse.Position;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        var takes = CarriedCard.Of(data) is { } card && _takes(card);
        if (takes && !_over) Dress(true);
        return takes;
    }

    public override void _DropData(Vector2 atPosition, Variant data) { if (CarriedCard.Of(data) is { } card) _drop(card); }
}
