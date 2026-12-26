// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

public static partial class DeckList
{
    /// <summary>Opens the section of cards kept beside the deck; its lines are never dealt.</summary>
    public const string SideHeader = "SIDE:";

    /// <summary>Opens the cards a game sets aside at setup; they are dealt like the main lines, the header is for the reader.</summary>
    public const string ExtraHeader = "EXTRA:";

    /// <summary>Returns to the main lines after a <see cref="SideHeader"/> section.</summary>
    public const string MainHeader = "MAIN:";

    public sealed partial record Parsed
    {
        /// <summary>The lines of the <see cref="SideHeader"/> section: kept with the deck, not part of what is played.</summary>
        public IReadOnlyList<Entry> Side { get; init; } = Array.Empty<Entry>();
    }
}
