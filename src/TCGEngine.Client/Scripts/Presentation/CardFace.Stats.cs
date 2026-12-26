// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    private void DrawStatLine(Font font, Vector2 baseline, string text, int preferredSize, Color color, string? detail = null)
    {
        var width = ReadableWidth(baseline.X, baseline.Y - 6, 208);
        var combined = detail is null ? text : $"{text}   {detail}";
        var size = StatFontSize(font, combined, preferredSize, width);
        if (Fanned)
        {
            // In a fan the values stand left, where the next card leaves them visible; two rows when one is too wide.
            var rows = size > 12 || !combined.Contains(" · ", StringComparison.Ordinal) ? new[] { combined }
                : combined.Split(" · ", 2, StringSplitOptions.TrimEntries);
            var rowSize = rows.Min(row => StatFontSize(font, row, preferredSize, width));
            for (var i = 0; i < rows.Length; i++)
                DrawString(font, baseline - new Vector2(0, (rows.Length - 1 - i) * (rowSize + 2)), rows[i], HorizontalAlignment.Left, width, rowSize, color);
            return;
        }
        if (detail is not null && font.GetStringSize(combined, fontSize: size).X > width)
        {
            // The existing footer has room for two 10px lines; do not truncate a live value
            // or shrink below the readability floor to accommodate its damage suffix.
            DrawString(font, baseline - new Vector2(0, 12), text, HorizontalAlignment.Right, width, 10, color);
            DrawString(font, baseline, detail, HorizontalAlignment.Right, width, 10, color);
            return;
        }
        DrawString(font, baseline, combined, HorizontalAlignment.Right, width, size, color);
    }

    internal static int StatFontSize(Font font, string text, int preferredSize, float width = 208)
    {
        var size = preferredSize;
        while (size > 10 && font.GetStringSize(text, fontSize: size).X > width) size--;
        return size;
    }
}
