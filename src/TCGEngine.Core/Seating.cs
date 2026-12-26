// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// How a multi-player match is seated: who counts as an opponent of whom.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this is in the core.</b> It lived in one game module, and that was the last thing
/// standing between the lobby and the question "what does two-versus-two mean". The lobby knows
/// the option it offered; whether that is two teams of two or four players each fighting alone
/// depends on the game's losing conditions, and a duel that means something different by it -
/// last player standing, or the whole other team - cannot be answered by the lobby either.
/// </para>
/// <para>
/// <b>Two values, and that is the honest count.</b> A duel needs no value: one opponent is the
/// default. A free-for-all and a team seating are the two arrangements that need naming, because
/// both change what a loss means. A third value would be one game having an arrangement another
/// does not, and that game would have to grow this file - which is how a core stops being a core.
/// </para>
/// <para>
/// <b>Not the same question as the winner.</b> Seating says who is an opponent; how a game ends
/// once players have left is the resolver's question, and it takes the seating rather than being
/// one. That is why this is an enum and not a flag on the rules object.
/// </para>
/// </remarks>
public enum Seating
{
    /// <summary>Free-for-all: everyone is an opponent of everyone else.</summary>
    FreeForAll = 0,

    /// <summary>Two teams; a player's opponents are everyone on the other team.</summary>
    Teams = 1,
}