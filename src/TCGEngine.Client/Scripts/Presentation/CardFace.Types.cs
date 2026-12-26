// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    internal string RenderedTypeLine { get; private set; } = "";
    internal int RenderedTypeSize { get; private set; }

    private void DrawTypeLine(Font font, Vector2 baseline, string text, int preferredSize, Color color)
    {
        const float width = 208;
        const float available = width - 2;
        var size = preferredSize;
        while (size > 12 && font.GetStringSize(text, fontSize: size).X > available) size--;
        var fitted = text;
        if (font.GetStringSize(fitted, fontSize: size).X > available)
        {
            // Reuse the bounded grapheme-aware fitting path; do not split supplied type tokens into identities.
            var end = FittingRulePrefix(text, font, size, available, "…");
            fitted = text[..end].TrimEnd() + "…";
        }
        RenderedTypeLine = fitted;
        RenderedTypeSize = size;
        DrawString(font, baseline, fitted, HorizontalAlignment.Left, width, size, color);
    }
}
