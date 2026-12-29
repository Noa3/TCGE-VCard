// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>What a game threw when its rules asked for chance: coins or dice.</summary>
public enum RandomOutcomeKind
{
    /// <summary>Coins: each result is 1 (heads) or 2 (tails).</summary>
    Coin,

    /// <summary>Dice with <see cref="RandomOutcomeView.Sides"/> faces: each result is 1..Sides.</summary>
    Die,
}

/// <summary>
/// One coin flip or die roll a card or rule asked for (an attack's coin flip, a variant's die, a
/// dice card), as every player and spectator sees it.
/// </summary>
/// <param name="Sequence">Unique and increasing per match; a client animates each outcome once, and derives the
/// animation's look from it so every screen shows the same throw.</param>
/// <param name="Who">The player who flipped or rolled.</param>
/// <param name="Kind">Coins or dice.</param>
/// <param name="Sides">Faces per die (2 for coins).</param>
/// <param name="Results">One value per coin or die, in throw order.</param>
/// <param name="Why">The card or rule that asked, in English, for the caption (e.g. a card name, or "die").</param>
/// <param name="Crit">True when the flip is for a Crit (an optional field: an older end ignores it, and an absent one means
/// a plain flip of heads and tails).</param>
/// <remarks>
/// The results come from the match's own seeded random stream - the same draws the rules already made - so they
/// are identical on every screen and in every replay. Recording them must not draw anything new.
/// </remarks>
public sealed record RandomOutcomeView(
    long Sequence,
    PlayerId Who,
    RandomOutcomeKind Kind,
    int Sides,
    IReadOnlyList<int> Results,
    string Why,
    bool? Crit = null);

/// <summary>The match's recent coin flips and die rolls, oldest first (bounded; public information).</summary>
public sealed record RandomOutcomeFeedView(IReadOnlyList<RandomOutcomeView> Recent);
