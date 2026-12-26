// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    internal string RenderedTitle { get; private set; } = "";
    internal int RenderedTitleSize { get; private set; }

    private void DrawTitle(Font font, Vector2 baseline, string text, float width, int preferredSize, Color color)
    {
        // In a fan the cost moves left with the visible edge, and the name gives way to it.
        width = ReadableWidth(baseline.X, baseline.Y - preferredSize / 2f, width);
        width -= DrawManaCost(font, baseline, width);
        var size = preferredSize;
        // Leave a small advance margin instead of letting the bounded draw cut the last glyph.
        var available = Math.Max(0, width - 2);
        while (size > 12 && font.GetStringSize(text, fontSize: size).X > available) size--;
        var title = text;
        if (font.GetStringSize(title, fontSize: size).X > available)
        {
            var starts = StringInfo.ParseCombiningCharacters(text);
            var low = 0;
            var high = starts.Length;
            title = "…";
            while (low < high)
            {
                var middle = (low + high + 1) / 2;
                var end = middle == starts.Length ? text.Length : starts[middle];
                var candidate = text[..end] + "…";
                if (font.GetStringSize(candidate, fontSize: size).X <= available)
                {
                    low = middle;
                    title = candidate;
                }
                else high = middle - 1;
            }
        }
        RenderedTitle = title;
        RenderedTitleSize = size;
        DrawString(font, baseline, title, HorizontalAlignment.Left, width, size, color);
    }
}
