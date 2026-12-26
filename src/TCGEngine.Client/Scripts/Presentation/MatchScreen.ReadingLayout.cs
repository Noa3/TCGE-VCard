// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    // Session-only reading layout; never changes saved preferences or gameplay state.
    private bool _compactReading;

    private void InitializePreviewReadingLayout() =>
        _previewPanel.GetNode<CheckButton>("Content/Details/CompactReading").Visible = false;

    /// <summary>Where the card reading panel must not stand, in global coordinates: a lesson's own panel.</summary>
    public Rect2? ReadingKeepOut { get; set; }

    /// <summary>The card in the reading panel; null while none is read.</summary>
    public CardView? ReadingCard => _previewPanel.Visible ? _preview.Card : null;

    /// <summary>Where the card reading panel is now, in global coordinates; null while no card is read.</summary>
    public Rect2? ReadingRect => _previewPanel.Visible ? _previewPanel.GetGlobalRect() : null;

    /// <summary>The panel's place beside what it must not cover: where it belongs, else right of it, else left of it.</summary>
    private Vector2 BesideKeepOut(Vector2 home) => FreePlace(home, _previewPanel.Size, KeptOut()) ?? home;

    private List<Rect2> KeptOut()
    {
        var kept = new List<Rect2>(2); var inverse = GetGlobalTransform().AffineInverse();
        if (ReadingKeepOut is { } lesson) kept.Add((inverse * lesson).Grow(12));
        if (_ring?.Area is { } symbols) kept.Add((inverse * symbols).Grow(12));
        return kept;
    }

    /// <summary>The first place on the panel's own height that covers nothing kept out, or null.</summary>
    private Vector2? FreePlace(Vector2 home, Vector2 size, List<Rect2> kept)
    {
        bool Free(float x) => x >= 12 && x + size.X <= Size.X - 12 && kept.All(other => !other.Intersects(new Rect2(new Vector2(x, home.Y), size)));
        if (Free(home.X)) return home;
        foreach (var other in kept)
        {
            if (Free(other.End.X)) return home with { X = other.End.X };
            if (Free(other.Position.X - size.X)) return home with { X = other.Position.X - size.X };
        }
        return null;
    }

    /// <summary>
    /// Stands the panel of a held hand card between the head of the screen and the hand, beside a lesson's panel and the card's
    /// symbols. Where the screen is too low for that, it ends above the symbols and its text gets a little smaller.
    /// </summary>
    private void PlaceTouchReading(float floor)
    {
        const float top = 12;
        var kept = KeptOut(); var width = PreviewReadingEnvelope().X;
        var floors = kept.Select(other => other.Position.Y).Where(y => y < floor && y > floor * .4f).OrderDescending().Prepend(floor);
        foreach (var end in floors)
        {
            var (font, height) = FitTouchReading(end - top); var size = new Vector2(width, height);
            if (FreePlace(new Vector2(_previewHome.X, Math.Max(top, Math.Min(_previewHome.Y, end - height))), size, kept) is not { } place) continue;
            Stand(font, size, place);
            return;
        }
        var (least, tall) = FitTouchReading(floor - top);
        Stand(least, new Vector2(width, tall), new Vector2(_previewHome.X, Math.Max(top, Math.Min(_previewHome.Y, floor - tall))));

        void Stand(int font, Vector2 size, Vector2 place)
        {
            if (_previewText.GetThemeFontSize("font_size") != font) _previewText.AddThemeFontSizeOverride("font_size", font);
            _previewPanel.Size = size; _previewPanel.Position = place;
        }
    }

    private readonly Dictionary<(string Text, float Available, float Others), (int Font, float Height)> _touchFits = [];
    private const float TouchDetails = 390;
    private const int TouchHeading = 28, TouchText = 23, TouchSmallestText = 17;

    /// <summary>
    /// The panel under a finger only shows: nobody can reach a switch or scroll in it, because it goes when the finger leaves
    /// the card. It has no switches, and its text is as large as fits without scrolling.
    /// </summary>
    private bool TouchReading => DeviceUi.IsMobile;

    private void PrepareTouchReading()
    {
        if (!TouchReading) return;
        var details = _previewPanel.GetNode<VBoxContainer>("Content/Details");
        details.CustomMinimumSize = new Vector2(TouchDetails, 0);
        details.GetNode<Label>("Heading").AddThemeFontSizeOverride("font_size", TouchHeading);
        foreach (var name in new[] { "Pin", "CompactReading", "TextSize", "AltHint" }) details.GetNode<Control>(name).Visible = false;
    }

    /// <summary>The largest text size at which the whole description stands in the height there is, and the panel's height with it.</summary>
    private (int Font, float Height) FitTouchReading(float available)
    {
        var details = _previewPanel.GetNode<VBoxContainer>("Content/Details");
        var scroll = details.GetNode<ScrollContainer>("Scroll");
        var frame = _previewPanel.GetThemeStylebox("panel").GetMinimumSize().Y;
        var others = details.GetChildren().OfType<Control>().Where(child => child.Visible && child != scroll)
            .Sum(child => child.GetCombinedMinimumSize().Y + details.GetThemeConstant("separation"));
        // Asked every frame while a card is held: measured again only when something on the panel changed.
        var asked = (_previewText.Text, available, others + frame);
        if (_touchFits.TryGetValue(asked, out var known)) return known;
        if (_touchFits.Count > 16) _touchFits.Clear();
        // A scroll bar that shows for a moment narrows the text, which then needs the line that keeps the bar: count its width in.
        var width = TouchDetails - 4 - scroll.GetVScrollBar().GetCombinedMinimumSize().X;
        var font = _previewText.GetThemeFont("font"); var spacing = _previewText.GetThemeConstant("line_spacing");
        for (var size = TouchText; ; size--)
        {
            var line = font.GetHeight(size); var text = font.GetMultilineStringSize(_previewText.Text, HorizontalAlignment.Left, width, size).Y;
            var height = text + Mathf.Ceil(text / line) * spacing + 4;
            if (height > available - frame - others && size > TouchSmallestText) continue;
            return _touchFits[asked] = (size, Math.Min(available, Math.Max(_preview.GetCombinedMinimumSize().Y + frame, height + others + frame)));
        }
    }

    private Vector2 PreviewReadingEnvelope()
    {
        if (TouchReading)
        {
            var style = _previewPanel.GetThemeStylebox("panel").GetMinimumSize().X;
            var gap = _previewPanel.GetNode<HBoxContainer>("Content").GetThemeConstant("separation");
            var (font, height) = FitTouchReading(Math.Max(_previewHomeSize.Y, _hand.Position.Y - 128));
            if (!_handPreview && _previewText.GetThemeFontSize("font_size") != font) _previewText.AddThemeFontSizeOverride("font_size", font);
            return new Vector2(_preview.GetCombinedMinimumSize().X + gap + TouchDetails + style, height);
        }
        if (!_compactReading) return _previewHomeSize;
        var content = _previewPanel.GetNode<HBoxContainer>("Content");
        var width = _previewHomeSize.X - _preview.GetCombinedMinimumSize().X - content.GetThemeConstant("separation");
        return new Vector2(Math.Max(_previewPanel.GetCombinedMinimumSize().X, width), _previewHomeSize.Y);
    }

    public void OnPreviewCompactToggled(bool compact)
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _previewPanel is null || _preview is null) return;
        _compactReading = compact;
        _preview.Visible = !compact;
        ApplyPreviewReadingLayout();
        // Hiding the face invalidates container minimum sizes; settle against the updated layout too.
        Callable.From(ApplyPreviewReadingLayout).CallDeferred();
    }

    private void ApplyPreviewReadingLayout()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion() || _previewPanel is null) return;
        _previewPanel.Size = PreviewReadingEnvelope();
        if (_boardPreview) ClampBoardPreview();
        else if (_handPreview) ClampHandPreview();
    }
}
