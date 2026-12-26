// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

// The living field under a seat can echo the figures standing on that player's cards (bits of a motif mask). A game
// with card figures adds its bits in its own folder; without one the mask stays empty.
public partial class ArenaTable
{
    static partial void AddFigureMotif(CardView card, ref int motifs);
}
