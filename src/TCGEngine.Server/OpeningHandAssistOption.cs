// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

/// <summary>
/// Which games' rules modules read the opening-hand assist house rule, and the key their
/// <c>MatchConfig.Options</c> carries it under.
/// </summary>
/// <remarks>
/// <b>A capability list, not a game-specific branch.</b> One game's rules module reads
/// <c>MatchConfig.Options["opening-hand-assist"] == "true"</c> today (rule 6.1.1.4b: redraw an
/// opening hand without a Power Level 8 VTuber, replaced by dealing one directly). Another game's rules
/// module reads the same key for the same room-wide switch (its own meaning: 2 to 5 random lands
/// in the first opening hand, as far as the deck allows; mulligans unchanged). Adding a further
/// game is meant to be the one line below, not a rewrite of the lobby, the room or the client form
/// that already generalize over "does this game support it".
/// </remarks>
public static class OpeningHandAssistOption
{
    /// <summary>The key a supporting game's <see cref="TCGEngine.Core.MatchConfig.Options"/> carries the rule under.</summary>
    public const string OptionKey = "opening-hand-assist";

    private static readonly HashSet<string> SupportedGames = new(StringComparer.Ordinal) {
        "vcard",
    };

    /// <summary>Whether the named game's rules module understands the opening-hand assist option.</summary>
    public static bool Supports(string? gameId) => gameId is not null && SupportedGames.Contains(gameId);
}
