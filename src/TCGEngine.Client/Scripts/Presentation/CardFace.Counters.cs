// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class CardFace
{
    private void DrawCompactCounters(Font font, CardView card)
    {
        const int fontSize = 14;
        var layout = CompactBadges(font);
        var text = layout.CounterText;
        if (text.Length == 0) return;
        // Two pixels of advance room preserve the final glyph instead of relying
        // on DrawString's otherwise silent width clipping.
        var width = layout.Counters.Size.X;
        // Reserve a separate row below token/damage state. An opaque local backing
        // keeps public counters readable independently of the downloaded artwork.
        var badge = layout.Counters;
        // A VTuber's tokens are chips of their own colour; the gold-rimmed strip stays for every other game.
        if (DrawVCardTokenChips(font, new Rect2(badge.Position, new Vector2(208, badge.Size.Y)), 13)) return;
        DrawRect(badge, MatchStyle.Ink);
        DrawRect(badge, MatchStyle.Gold, false, 1);
        DrawString(font, new Vector2(24, 91), text, HorizontalAlignment.Left, width - 16, fontSize, Colors.White);
    }
}
