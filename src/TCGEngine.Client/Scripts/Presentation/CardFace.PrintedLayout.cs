// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    internal bool PreservesPrintedLayout => DisplayMode == CardDisplayMode.Full && HasCachedImage
        && (_artworkEntry?.ArtLayout is "normal" or "full-art" or "special" || PictureIsWholeCard);
    private const bool PictureIsWholeCard = false;
    internal Rect2 PrintedLiveStateBounds { get; private set; }
    internal Rect2 PrintedBitmapBounds
    {
        get
        {
            if (!PreservesPrintedLayout) return default;
            var texture = CachedImage!;
            var area = new Rect2(Vector2.Zero, RenderSize);
            var scale = Math.Min(area.Size.X / texture.GetWidth(), area.Size.Y / texture.GetHeight());
            var size = texture.GetSize() * scale;
            return new Rect2(area.GetCenter() - size / 2, size);
        }
    }

    private void DrawPrintedBitmap(Font font, Color border)
    {
        var texture = CachedImage!;
        DrawRect(new Rect2(Vector2.Zero, RenderSize), MatchStyle.Ink);
        DrawTextureRect(texture, PrintedBitmapBounds, false);
        // Original title, mana symbols, rules, full-art and frame are already in the verified bitmap.
        // Only live gameplay badges overlay the illustration; no footer duplicates the printed card.
        var layout = PrintedBadges(font);
        PrintedLiveStateBounds = layout.Protected;
        RenderedTitle = Card!.Name; RenderedTitleSize = 0;
        RenderedManaCost = Card.PrintedManaCost ?? ""; RenderedManaCostBounds = default;
        if (layout.Stats.HasArea())
        {
            var badge = layout.Stats;
            DrawRect(badge, MatchStyle.Ink with { A = .94f });
            for (var i = 0; i < layout.Lines.Length; i++)
                DrawString(font, badge.Position + new Vector2(4, 19 + i * 18), layout.Lines[i], HorizontalAlignment.Center, badge.Size.X - 8, layout.FontSize,
                    Card.Damage > 0 ? MatchStyle.Danger : Colors.White);
        }
        if (Card.Counters.Count > 0 && !DrawVCardTokenChips(font, layout.Counters, 11))
        {
            var badge = layout.Counters;
            DrawRect(badge, MatchStyle.Ink with { A = .94f });
            DrawString(font, badge.Position + new Vector2(4, 16), CounterSummary(Card), HorizontalAlignment.Left, badge.Size.X - 8, 11, MatchStyle.Text);
        }

        if (Selected || Targetable || Playable)
            DrawRect(new Rect2(1, 1, RenderSize.X - 2, RenderSize.Y - 2), border, false, 2);
    }
}
