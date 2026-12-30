// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The reading panel's side of the cards under a VTuber: small pictures with their Power Level beside the text, a press or a
/// hover that reads one of them in full, one press back, and the lower form's ability written out where the player looks for it.
/// </summary>
/// <remarks>
/// Everything is read from the current view (<see cref="VCardUnder"/>): a server that sends no such cards, a face-down VTuber and a
/// card that left the table show nothing here.
/// </remarks>
public partial class MatchScreen
{
    private VBoxContainer? _underBox;
    private Button? _underBack;
    private CardInstanceId? _underHost;

    /// <summary>The VTuber whose card underneath the panel reads now, for checks; null while the panel reads a card of its own.</summary>
    internal CardInstanceId? ReadingUnderHost => _underHost;

    /// <summary>The pictures of the cards under the card in the panel, for checks.</summary>
    internal IReadOnlyList<Button> UnderThumbnails => _underBox is null ? [] : _underBox.GetChildren().OfType<HFlowContainer>().SelectMany(row => row.GetChildren().OfType<Button>()).ToArray();

    /// <summary>The button that returns from a card underneath to its VTuber, for checks.</summary>
    internal Button? UnderBackButton => _underBack;

    private bool ThumbnailsCanBePressed => true;
    private bool _underAutoHeld;

    private void RefreshCardsUnder(CardView? card)
    {
        if (card is null || _view is null || _artworkGameId != "vcard") { _underHost = null; if (_underBox is not null) { _underBox.Visible = false; _underBack!.Visible = false; } return; }
        var anchor = card;
        if (_underHost is { } host && _view.AllKnownCards.FirstOrDefault(known => known.Id == host) is { } hostCard
            && (VCardUnder.Below(_view, host).Any(under => under.Id == card.Id) || VCardUnder.Attached(_view, host).Any(under => under.Id == card.Id)))
            anchor = hostCard;
        else _underHost = null;
        var below = VCardUnder.Below(_view, anchor.Id); var attached = VCardUnder.Attached(_view, anchor.Id);
        if (_underBox is null && below.Count + attached.Count == 0) return;
        EnsureUnderNodes();
        _underBack!.Visible = anchor.Id != card.Id;
        _underBack.Text = "◀ " + UiLocalization.Text("match.vcard.under.back", anchor.Name);
        foreach (var child in _underBox!.GetChildren()) { _underBox.RemoveChild(child); child.QueueFree(); }
        _underBox.Visible = below.Count + attached.Count > 0;
        AddUnderRow(anchor, "match.vcard.under.heading", below, card.Id);
        AddUnderRow(anchor, "match.vcard.under.attached", attached, card.Id);
        UnderAbilityShown = "";
        // What the evolved card still does stands where the player looks, under its pictures; a phone's panel says it in its own text.
        if (anchor.Id != card.Id && VCardCardText.IsEffect(card.OracleText))
        {
            // The printed face cuts a long text short; a card read from underneath is read in full here.
            var full = new Label { Text = VCardCardText.Read(card.OracleText, CardTextLocale), AutowrapMode = TextServer.AutowrapMode.WordSmart, AutoTranslateMode = AutoTranslateModeEnum.Disabled, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(TouchReading ? 380 : 220, 0) };
            full.AddThemeFontSizeOverride("font_size", TouchReading ? 24 : 17); _underBox.AddChild(full);
        }
        if (anchor.Id == card.Id && VCardUnder.AbilityBelow(_view, card) is { } lower)
        {
            UnderAbilityShown = UiLocalization.Text("match.vcard.under.ability", lower.Name) + "\n" + VCardCardText.Read(lower.OracleText, CardTextLocale);
            var head = new Label { Text = UnderAbilityShown, AutowrapMode = TextServer.AutowrapMode.WordSmart, AutoTranslateMode = AutoTranslateModeEnum.Disabled, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(TouchReading ? 380 : 220, 0) };
            head.AddThemeFontSizeOverride("font_size", TouchReading ? 24 : 17); head.AddThemeColorOverride("font_color", MatchStyle.Mint);
            _underBox.AddChild(head);
        }
    }

    /// <summary>The lower form's ability as the panel of an evolved card says it, for checks.</summary>
    internal string UnderAbilityShown { get; private set; } = "";

    private void EnsureUnderNodes()
    {
        if (_underBox is not null) return;
        var details = _previewPanel.GetNode<VBoxContainer>("Content/Details");
        _underBack = new Button { Name = "UnderBack", Visible = false, Alignment = HorizontalAlignment.Left, AutoTranslateMode = AutoTranslateModeEnum.Disabled, FocusMode = Control.FocusModeEnum.All };
        _underBack.AddThemeFontSizeOverride("font_size", TouchReading ? 22 : 16);
        _underBack.Pressed += ReturnFromUnder;
        details.AddChild(_underBack); details.MoveChild(_underBack, 0);
        _underBox = new VBoxContainer { Name = "CardsUnder", Visible = false, MouseFilter = MouseFilterEnum.Pass };
        _underBox.AddThemeConstantOverride("separation", 4);
        details.AddChild(_underBox); details.MoveChild(_underBox, details.GetNode("Heading").GetIndex() + 1);
    }

    private void AddUnderRow(CardView host, string headingKey, IReadOnlyList<CardView> cards, CardInstanceId shown)
    {
        if (cards.Count == 0) return;
        var heading = new Label { Text = UiLocalization.Text(headingKey), AutoTranslateMode = AutoTranslateModeEnum.Disabled, MouseFilter = MouseFilterEnum.Ignore };
        heading.AddThemeFontSizeOverride("font_size", TouchReading ? 20 : 15); heading.AddThemeColorOverride("font_color", MatchStyle.Muted);
        _underBox!.AddChild(heading);
        var row = new HFlowContainer { MouseFilter = MouseFilterEnum.Pass }; row.AddThemeConstantOverride("h_separation", 6); row.AddThemeConstantOverride("v_separation", 6);
        _underBox.AddChild(row);
        foreach (var under in cards) row.AddChild(UnderThumbnail(host, under, under.Id == shown));
    }

    private Button UnderThumbnail(CardView host, CardView under, bool shown)
    {
        var picture = TouchReading ? new Vector2(86, 120) : new Vector2(66, 92);
        var caption = TouchReading ? 30f : 24f;
        var size = picture + new Vector2(0, caption);
        var level = under.Types.Contains("Vt", StringComparer.Ordinal) ? UiLocalization.Text("match.vcard.under.level", VCardUnder.LevelOf(under)) : "";
        var button = new Button
        {
            Name = "Under" + under.Id.Value, CustomMinimumSize = size, ClipContents = true, FocusMode = Control.FocusModeEnum.All, AutoTranslateMode = AutoTranslateModeEnum.Disabled,
            TooltipText = UiLocalization.Text("match.vcard.under.tooltip", under.Name, level.Length > 0 ? level : under.Types.FirstOrDefault() ?? ""),
        };
        var edge = shown ? MatchStyle.Gold : MatchStyle.Muted with { A = .55f };
        foreach (var state in new[] { "normal", "hover", "pressed", "focus" })
            MatchStyle.AddBox(button, state, new Color(0, 0, 0, 0), state == "normal" ? edge : MatchStyle.Gold, 4);
        var face = new CardFace { MouseFilter = MouseFilterEnum.Ignore, Size = CardFace.FaceSize, Scale = Vector2.One * (picture.X / CardFace.FaceSize.X) };
        button.AddChild(face); face.SetCard(under);
        if (level.Length > 0)
        {
            var label = new Label { Text = level, MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ClipText = true };
            label.AddThemeFontSizeOverride("font_size", TouchReading ? 22 : 16); label.AddThemeColorOverride("font_color", Colors.White);
            label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide); label.OffsetTop = -caption; label.OffsetBottom = 0; button.AddChild(label);
        }
        if (!TouchReading) button.MouseEntered += () => OpenUnder(host.Id, under.Id, pin: false);
        button.Pressed += () => OpenUnder(host.Id, under.Id, pin: true);
        return button;
    }

    /// <summary>Reads a card under a VTuber in the panel, in full; a press keeps it there until the player goes back.</summary>
    private void OpenUnder(CardInstanceId host, CardInstanceId id, bool pin)
    {
        if (_view is null || !IsInsideTree()) return;
        var card = VCardUnder.Below(_view, host).Concat(VCardUnder.Attached(_view, host)).FirstOrDefault(under => under.Id == id);
        if (card is null) return;
        if (_preview.Card?.Id == id && !pin) return;
        var held = PreviewPinned;
        _underHost = host; Preview(card);
        _boardPreview = true; _previewPin.Visible = true; _previewPin.ButtonPressed = pin || held;
        PositionBoardPreview(Pointer); ClampBoardPreview();
    }

    /// <summary>One press from a card underneath back to the VTuber it lies under.</summary>
    private void ReturnFromUnder()
    {
        if (_underHost is not { } host || _view is null) return;
        var card = _view.AllKnownCards.FirstOrDefault(known => known.Id == host);
        var held = PreviewPinned;
        _underHost = null;
        if (card is null) { Preview(null); return; }
        Preview(card);
        _boardPreview = true; _previewPin.Visible = true; _previewPin.ButtonPressed = held;
        PositionBoardPreview(Pointer); ClampBoardPreview();
    }

    /// <summary>
    /// What an evolved VTuber still does, written under its own text: it keeps the effect of its lowest form and prints none, so
    /// the text the player looks for lies on the card underneath. Empty when there is nothing to say.
    /// </summary>
    private string UnderAbilityBlock(CardView card)
    {
        if (_view is null || VCardUnder.AbilityBelow(_view, card) is not { } lower) return "";
        return "\n\n" + UiLocalization.Text("match.vcard.under.ability", lower.Name) + "\n" + VCardCardText.Read(lower.OracleText, CardTextLocale);
    }

    /// <summary>The same for the panel under a finger: the lower form's text and its explanations take the place of "no effect".</summary>
    private CardView? UnderAbilityOf(CardView card) => _view is null ? null : VCardUnder.AbilityBelow(_view, card);

    /// <summary>For checks: reads a card in the panel as a hover over it does, and keeps it there.</summary>
    internal void ReadForCheck(CardView card, bool pin)
    {
        Preview(card); _boardPreview = true; _previewPin.Visible = true; _previewPin.ButtonPressed = pin;
        PositionBoardPreview(Pointer); ClampBoardPreview();
    }

    /// <summary>For checks: what the panel says, its card's own text and the lower form's ability.</summary>
    internal string ReadingText => _previewText.Text;

    /// <summary>For checks: reads one of the cards under a VTuber, as a press on its picture does.</summary>
    internal void OpenUnderForCheck(CardInstanceId host, CardInstanceId under) => OpenUnder(host, under, pin: true);

    /// <summary>For checks: where the hand lies, which the card of a bot's move must not cover.</summary>
    internal Rect2 HandArea => _hand.GetGlobalRect();

    /// <summary>
    /// On a phone the panel of a card goes when the finger leaves it, and the pictures under it could never be pressed. A card
    /// with cards under it therefore stays open as if pinned, until the next tap outside the panel.
    /// </summary>
    private void HoldUnderOnTouch()
    {
        if (!TouchReading || !_boardPreview || _underBox is not { Visible: true }) { if (!_boardPreview || _underBox is not { Visible: true }) _underAutoHeld = false; return; }
        _previewPin.Visible = true;
        if (!_previewPin.ButtonPressed) { _previewPin.ButtonPressed = true; _underAutoHeld = true; }
    }

    /// <summary>A tap outside the panel ends such a held card; the tap itself then goes on to whatever lies there.</summary>
    private void ReleaseUnderOnTap(InputEvent input)
    {
        if (!_underAutoHeld || !_previewPanel.Visible) return;
        var position = input switch { InputEventMouseButton { Pressed: true } press => press.Position, InputEventScreenTouch { Pressed: true } touch => touch.Position, _ => (Vector2?)null };
        if (position is not { } at) return;
        if (_previewPanel.GetGlobalRect().HasPoint(at) || _previewPin.GetGlobalRect().HasPoint(at)) return;
        _underAutoHeld = false; _previewPin.ButtonPressed = false; _underHost = null; Preview(null);
    }
}
