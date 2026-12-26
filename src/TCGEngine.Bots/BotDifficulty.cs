// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Bots;

/// <summary>
/// How hard the bot tries. Casual, Normal and Hard differ in search depth, not in rule access: they decide from their
/// own seat's view. Ultra is the exception and openly knows every card.
/// </summary>
public enum BotDifficulty
{
    /// <summary>Takes the first reasonable action. Fast, and easy to beat.</summary>
    Casual,

    /// <summary>Scores actions and picks the best one. The default.</summary>
    Normal,

    /// <summary>
    /// Scores actions and looks one opponent reply ahead on the public board. What that lookahead
    /// weighs is each game's own bot's business.
    /// </summary>
    Hard,

    /// <summary>
    /// Hard plus lookahead with every card known, by design: at a real decision it plays each candidate out in a
    /// sandbox of the whole match - both hands, both libraries in order - and takes a clearly better one.
    /// Its driver hands it the match, server-side only; without that it plays exactly like Hard. Openly a cheating
    /// level. A bot without such a sandbox treats it as its strongest level.
    /// </summary>
    Ultra,
}
