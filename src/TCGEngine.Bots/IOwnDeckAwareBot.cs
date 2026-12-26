// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Bots;

/// <summary>Opt-in: a bot that is told the list of the deck its own seat brought.</summary>
/// <remarks>
/// <para>
/// <b>Fair information.</b> A player knows the list they registered; they do not know its order or the
/// opponent's list. The drivers (<see cref="BotMatchRunner"/>, the server's match room) hand each bot seat
/// exactly the card ids its own seat was dealt from, once, when the match starts.
/// </para>
/// <para>
/// <b>Optional.</b> A bot that never receives a list plays as it would without this interface, and a
/// wrapper that forwards the other bot interfaces must forward this one too or the bot silently loses it.
/// </para>
/// </remarks>
public interface IOwnDeckAwareBot
{
    /// <summary>The card ids of the seat's own deck list (one entry per copy), in any order.</summary>
    void UseOwnDeck(IReadOnlyList<string> cardIds);
}
