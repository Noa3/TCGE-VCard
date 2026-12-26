// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Bots;

/// <summary>
/// A bot must submit an action for the seat that was asked and follow the engine's legal-action
/// contract. Callers must check the returned actor before invoking the trusted engine API.
/// The current interface receives full <see cref="MatchState"/>; it is not an isolated player-view
/// boundary and does not prevent a bot from inspecting hidden information or mutating state.
/// </summary>
/// <remarks>
/// <para>
/// <b>Legal actions are a contract, not a sandbox.</b> The engine validates submitted actions,
/// but this interface does not constrain the information available to bot implementations.
/// Replacing the full-state parameter with an authorized observation is separate work.
/// </para>
/// <para>
/// <b>Why this exists next to the game-specific bot interfaces.</b> When one game's interface was
/// the only one, a second game had no way to seat a bot at all. The game-specific interfaces stay
/// for callers that name them; the server talks to this one, because "a seat needs a player" is a
/// question every game asks.
/// </para>
/// </remarks>
public interface ITcgBot
{
    /// <summary>Display name, shown in logs and the match view.</summary>
    string Name { get; }

    /// <summary>
    /// Chooses one action for the current situation. Must return null when the bot prefers to
    /// pass, in which case the caller submits <see cref="PassPriorityAction"/> when that is legal.
    /// </summary>
    GameAction? Decide(MatchState state, PlayerId self, IReadOnlyList<LegalAction> legalActions);
}
