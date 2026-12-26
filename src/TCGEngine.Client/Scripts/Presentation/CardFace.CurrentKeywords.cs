// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    internal IReadOnlyList<string> RenderedFullKeywordLines { get; private set; } = Array.Empty<string>();

    private Rect2 FullKeywordBounds
    {
        get
        {
            if (!Revealed || Card is null || DisplayMode != CardDisplayMode.Full || !CardKeywordLabels.HasLabels(Card))
                return default;
            var top = PreservesPrintedLayout ? Math.Max(76, PrintedBadges(ThemeDB.FallbackFont).Protected.End.Y + 4) : 76;
            return new Rect2(16, top, 208, 38);
        }
    }

    // A held card: what its text does not print, in one row above its values and inside what the fan leaves visible -
    // never across the picture. The board keeps its own plates.
    private void DrawHandKeywords(Font font)
    {
        var names = CardKeywordLabels.HandNames(Card, UiLocalization.Text);
        RenderedFullKeywordLines = names.Length == 0 ? Array.Empty<string>() : new[] { names };
        if (names.Length == 0) return;
        var width = ReadableWidth(16, 296, 208);
        var plate = new Rect2(14, 284, Math.Min(width + 2, font.GetStringSize(names, fontSize: 12).X + 10), 18);
        DrawRect(plate, MatchStyle.Ink with { A = .9f });
        DrawString(font, new Vector2(19, 297), names, HorizontalAlignment.Left, plate.Size.X - 8, 12, Colors.White);
    }

    private void DrawFullCurrentKeywords(Font font)
    {
        var bounds = FullKeywordBounds;
        if (!bounds.HasArea()) return;
        if (InHand && !PreservesPrintedLayout) { DrawHandKeywords(font); return; }
        // A whole printed card names its own type; a plate of ours would lie on its picture.
        if (PictureIsWholeCard) { RenderedFullKeywordLines = Wrap(CardKeywordLabels.Names(Card, UiLocalization.Text), font, 12, 200, 2); return; }
        if (DrawVCardKeywordPlate(font, new Rect2(bounds.Position + new Vector2(0, 7), new Vector2(bounds.Size.X, 25)), 12))
        {
            // The badges are the VCard card's current keywords; checks read them as the rendered lines.
            RenderedFullKeywordLines = RenderedVCardChips;
            if (PreservesPrintedLayout) PrintedLiveStateBounds = LiveBadgeProtectionBounds;
            return;
        }
        // Current, authorized state is separate from immutable printed rules and cached artwork.
        // Long lists use an explicit ellipsis; the existing inspector retains the complete labels.
        RenderedFullKeywordLines = Wrap(CardKeywordLabels.Names(Card, UiLocalization.Text), font, 12, 200, 2);
        var plate = bounds;
        // A short label on an illustrated fallback does not need to cover the whole inlay.
        // Keep the original text baseline and full-width layout for printed or legacy images.
        if (!HasCachedImage && RenderedFullKeywordLines.Count == 1)
        {
            var width = font.GetStringSize(RenderedFullKeywordLines[0], fontSize: 12).X;
            plate = new Rect2(bounds.Position + new Vector2(0, 7), new Vector2(Math.Min(bounds.Size.X, width + 10), 25));
        }
        DrawRect(plate, MatchStyle.Ink with { A = .94f });
        for (var i = 0; i < RenderedFullKeywordLines.Count; i++)
            DrawString(font, bounds.Position + new Vector2(4, RenderedFullKeywordLines.Count == 1 ? 24 : 16 + i * 16),
                RenderedFullKeywordLines[i], HorizontalAlignment.Left, 200, 12, Colors.White);
        if (PreservesPrintedLayout) PrintedLiveStateBounds = LiveBadgeProtectionBounds;
    }
}
